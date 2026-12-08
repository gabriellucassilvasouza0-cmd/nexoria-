using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Nexoria.Core;

namespace Nexoria.Server.Auth
{
    public sealed class Account
    {
        public string Id, Name, NameKey, PasswordHash;
        public long CreatedUnix;
        public bool Banned;
    }

    /// <summary>Senha com PBKDF2-HMAC-SHA256 e sal aleatório. Nunca guarda nem registra a senha em texto.</summary>
    public static class PasswordHasher
    {
        public const int Iterations = 100000;
        const int SaltBytes = 16, HashBytes = 32;

        public static string Hash(string password)
        {
            byte[] salt = new byte[SaltBytes];
            using (RandomNumberGenerator rng = RandomNumberGenerator.Create()) rng.GetBytes(salt);
            return "pbkdf2-sha256$" + Iterations + "$" + Convert.ToBase64String(salt) + "$" + Convert.ToBase64String(Derive(password, salt, Iterations));
        }

        public static bool Verify(string password, string stored)
        {
            if (stored == null) return false;
            string[] p = stored.Split('$');
            int it;
            if (p.Length != 4 || p[0] != "pbkdf2-sha256" || !int.TryParse(p[1], out it) || it < 10000 || it > 10000000) return false;
            byte[] salt, want;
            try { salt = Convert.FromBase64String(p[2]); want = Convert.FromBase64String(p[3]); }
            catch (FormatException) { return false; }
            byte[] got = Derive(password, salt, it);
            int diff = got.Length ^ want.Length;
            for (int i = 0; i < Math.Min(got.Length, want.Length); i++) diff |= got[i] ^ want[i];
            return diff == 0;
        }

        static byte[] Derive(string password, byte[] salt, int iterations)
        {
            using (Rfc2898DeriveBytes k = new Rfc2898DeriveBytes(Encoding.UTF8.GetBytes(password), salt, iterations, HashAlgorithmName.SHA256))
                return k.GetBytes(HashBytes);
        }
    }

    public enum AuthCode { Ok, BadName, BadPassword, NameTaken, WrongCredentials, TooManyAttempts, Banned, BadToken, Busy }

    public sealed class AuthResult
    {
        public AuthCode Code;
        public Account Account;
        public string Token;   // só no login/cadastro; o servidor guarda apenas o hash
    }

    /// <summary>
    /// Contas locais (usuário + senha) e sessões por token. Thread-safe: chamado pelas threads das conexões.
    /// Google / Facebook / Play Games ficam para quando o criador cadastrar os apps (exigem IDs dele).
    /// </summary>
    public sealed class AccountService
    {
        static readonly Regex NameRule = new Regex("^[A-Za-z0-9_]{3,16}$");
        public const int MinPassword = 8, MaxPassword = 64;
        public const int SessionDays = 30;

        readonly object _lock = new object();
        readonly string _accountsPath, _sessionsPath;
        readonly Dictionary<string, Account> _byKey = new Dictionary<string, Account>();
        readonly Dictionary<string, Account> _byId = new Dictionary<string, Account>();
        readonly Dictionary<string, SessionInfo> _sessions = new Dictionary<string, SessionInfo>();   // hash do token -> sessão
        readonly Dictionary<string, List<long>> _failures = new Dictionary<string, List<long>>();      // ip ou conta -> horários
        readonly Dictionary<string, List<long>> _registrations = new Dictionary<string, List<long>>();
        readonly SemaphoreSlim _hashSlots = new SemaphoreSlim(4);   // limita CPU gasta com hash ao mesmo tempo

        public int MaxFailuresPer5Min = 10;
        public int MaxRegistrationsPerIpHour = 20;
        public Func<long> Clock = () => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        sealed class SessionInfo { public string AccountId; public long Expires; }

        public AccountService(string dataDir)
        {
            Directory.CreateDirectory(dataDir);
            _accountsPath = Path.Combine(dataDir, "accounts.json");
            _sessionsPath = Path.Combine(dataDir, "sessions.json");
            Load();
        }

        public int Count { get { lock (_lock) return _byId.Count; } }

        public Account Get(string id) { lock (_lock) { Account a; return _byId.TryGetValue(id, out a) ? a : null; } }

        public AuthResult Register(string name, string password, string ip)
        {
            if (name == null || !NameRule.IsMatch(name)) return Fail(AuthCode.BadName);
            if (password == null || password.Length < MinPassword || password.Length > MaxPassword) return Fail(AuthCode.BadPassword);
            long now = Clock();
            lock (_lock)
            {
                if (_byKey.ContainsKey(name.ToLowerInvariant())) return Fail(AuthCode.NameTaken);
                if (Recent(_registrations, ip, now, 3600) >= MaxRegistrationsPerIpHour) return Fail(AuthCode.TooManyAttempts);
            }
            string hash;
            if (!_hashSlots.Wait(10000)) return Fail(AuthCode.Busy);
            try { hash = PasswordHasher.Hash(password); } finally { _hashSlots.Release(); }
            lock (_lock)
            {
                string key = name.ToLowerInvariant();
                if (_byKey.ContainsKey(key)) return Fail(AuthCode.NameTaken);
                Account a = new Account { Id = NewId(), Name = name, NameKey = key, PasswordHash = hash, CreatedUnix = now };
                _byKey[key] = a; _byId[a.Id] = a;
                Note(_registrations, ip, now);
                SaveAccounts();
                return new AuthResult { Code = AuthCode.Ok, Account = a, Token = NewSession(a.Id, now) };
            }
        }

        public AuthResult Login(string name, string password, string ip)
        {
            long now = Clock();
            if (name == null || password == null || name.Length > 32 || password.Length > MaxPassword) return Fail(AuthCode.WrongCredentials);
            string key = name.ToLowerInvariant();
            Account a;
            lock (_lock)
            {
                if (Recent(_failures, "ip:" + ip, now, 300) >= MaxFailuresPer5Min || Recent(_failures, "acc:" + key, now, 300) >= MaxFailuresPer5Min)
                    return Fail(AuthCode.TooManyAttempts);
                _byKey.TryGetValue(key, out a);
            }
            bool ok;
            if (!_hashSlots.Wait(10000)) return Fail(AuthCode.Busy);
            try { ok = PasswordHasher.Verify(password, a != null ? a.PasswordHash : DummyHash); }   // mesmo custo com ou sem conta
            finally { _hashSlots.Release(); }
            lock (_lock)
            {
                if (a == null || !ok)
                {
                    Note(_failures, "ip:" + ip, now);
                    Note(_failures, "acc:" + key, now);
                    return Fail(AuthCode.WrongCredentials);
                }
                if (a.Banned) return Fail(AuthCode.Banned);
                return new AuthResult { Code = AuthCode.Ok, Account = a, Token = NewSession(a.Id, now) };
            }
        }

        /// <summary>Volta com o token salvo no aparelho (sem digitar a senha de novo).</summary>
        public AuthResult Resume(string token, string ip)
        {
            long now = Clock();
            if (string.IsNullOrEmpty(token) || token.Length > 128) return Fail(AuthCode.BadToken);
            lock (_lock)
            {
                if (Recent(_failures, "ip:" + ip, now, 300) >= MaxFailuresPer5Min) return Fail(AuthCode.TooManyAttempts);
                SessionInfo s;
                string h = TokenHash(token);
                if (!_sessions.TryGetValue(h, out s) || s.Expires < now)
                {
                    Note(_failures, "ip:" + ip, now);
                    return Fail(AuthCode.BadToken);
                }
                Account a;
                if (!_byId.TryGetValue(s.AccountId, out a)) return Fail(AuthCode.BadToken);
                if (a.Banned) return Fail(AuthCode.Banned);
                return new AuthResult { Code = AuthCode.Ok, Account = a };
            }
        }

        /// <summary>Banimento pelo painel do criador (persistido).</summary>
        public bool SetBanned(string name, bool banned)
        {
            lock (_lock)
            {
                Account a;
                if (name == null || !_byKey.TryGetValue(name.ToLowerInvariant(), out a)) return false;
                a.Banned = banned; SaveAccounts(); return true;
            }
        }

        public void Logout(string token)
        {
            if (string.IsNullOrEmpty(token)) return;
            lock (_lock) { if (_sessions.Remove(TokenHash(token))) SaveSessions(); }
        }

        static readonly string DummyHash = PasswordHasher.Hash("nexoria-dummy-password");

        static AuthResult Fail(AuthCode c) { return new AuthResult { Code = c }; }

        string NewSession(string accountId, long now)
        {
            byte[] b = new byte[32];
            using (RandomNumberGenerator rng = RandomNumberGenerator.Create()) rng.GetBytes(b);
            string token = Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');
            List<string> expired = new List<string>();
            foreach (KeyValuePair<string, SessionInfo> kv in _sessions) if (kv.Value.Expires < now) expired.Add(kv.Key);
            foreach (string k in expired) _sessions.Remove(k);
            _sessions[TokenHash(token)] = new SessionInfo { AccountId = accountId, Expires = now + SessionDays * 86400L };
            SaveSessions();
            return token;
        }

        public static string TokenHash(string token)
        {
            using (SHA256 sha = SHA256.Create()) return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(token)));
        }

        static string NewId()
        {
            byte[] b = new byte[12];
            using (RandomNumberGenerator rng = RandomNumberGenerator.Create()) rng.GetBytes(b);
            StringBuilder sb = new StringBuilder("a");
            foreach (byte x in b) sb.Append(x.ToString("x2"));
            return sb.ToString();
        }

        static int Recent(Dictionary<string, List<long>> d, string key, long now, long window)
        {
            List<long> l;
            if (key == null || !d.TryGetValue(key, out l)) return 0;
            l.RemoveAll(t => t < now - window);
            return l.Count;
        }

        static void Note(Dictionary<string, List<long>> d, string key, long now)
        {
            if (key == null) return;
            List<long> l;
            if (!d.TryGetValue(key, out l)) d[key] = l = new List<long>();
            l.Add(now);
        }

        // ------------------------------------------------------------ disco
        void Load()
        {
            if (File.Exists(_accountsPath))
            {
                List<object> list = Json.Arr(Json.Parse(File.ReadAllText(_accountsPath, Encoding.UTF8)));
                foreach (object o in list)
                {
                    Dictionary<string, object> d = Json.Obj(o);
                    Account a = new Account
                    {
                        Id = Json.Str(Json.Get(d, "id")), Name = Json.Str(Json.Get(d, "name")),
                        PasswordHash = Json.Str(Json.Get(d, "pw")), CreatedUnix = Json.Long(Json.Get(d, "created")),
                        Banned = Json.Bool(Json.Get(d, "banned")),
                    };
                    if (a.Id == null || a.Name == null) continue;
                    a.NameKey = a.Name.ToLowerInvariant();
                    _byId[a.Id] = a; _byKey[a.NameKey] = a;
                }
            }
            if (File.Exists(_sessionsPath))
            {
                Dictionary<string, object> d = Json.Obj(Json.Parse(File.ReadAllText(_sessionsPath, Encoding.UTF8)));
                if (d != null)
                    foreach (KeyValuePair<string, object> kv in d)
                    {
                        List<object> v = Json.Arr(kv.Value);
                        if (v != null && v.Count == 2) _sessions[kv.Key] = new SessionInfo { AccountId = Json.Str(v[0]), Expires = Json.Long(v[1]) };
                    }
            }
        }

        void SaveAccounts()
        {
            List<object> list = new List<object>();
            foreach (Account a in _byId.Values)
                list.Add(new Dictionary<string, object> { { "id", a.Id }, { "name", a.Name }, { "pw", a.PasswordHash }, { "created", a.CreatedUnix }, { "banned", a.Banned } });
            AtomicFile.Write(_accountsPath, Json.Serialize(list));
        }

        void SaveSessions()
        {
            Dictionary<string, object> d = new Dictionary<string, object>();
            foreach (KeyValuePair<string, SessionInfo> kv in _sessions) d[kv.Key] = new List<object> { kv.Value.AccountId, kv.Value.Expires };
            AtomicFile.Write(_sessionsPath, Json.Serialize(d));
        }
    }

    /// <summary>Escreve em arquivo temporário e troca de uma vez: queda de energia não deixa arquivo pela metade.</summary>
    public static class AtomicFile
    {
        public static void Write(string path, string content)
        {
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, content, new UTF8Encoding(false));
            if (File.Exists(path)) File.Replace(tmp, path, null);
            else File.Move(tmp, path);
        }
    }
}
