using System;
using System.Collections.Generic;
using System.Text;
using Nexoria.Core;
using Nexoria.Server.Auth;
using Nexoria.Server.Net;

namespace Nexoria.Server.Game
{
    /// <summary>
    /// Roda na thread de cada conexão: login (hash de senha é lento, não pode travar o jogo),
    /// limite de mensagens e validação básica. Depois do login, repassa tudo para o GameServer.
    /// </summary>
    public sealed class Gateway
    {
        public const int ProtocolVersion = 1;
        readonly AccountService _accounts;
        readonly GameServer _game;

        sealed class ConnState
        {
            public double Tokens;
            public DateTime Last = DateTime.UtcNow;
            public int Strikes, AuthAttempts;
        }

        public Gateway(AccountService accounts, GameServer game)
        {
            _accounts = accounts; _game = game;
        }

        public void Attach(WebHost host)
        {
            host.OnOpen = c => { c.Tag = null; Conn(c); };
            host.OnMessage = OnMessage;
            host.OnClose = c => { Forget(c); if (c.AccountId != null) _game.EnqueueClosed(c); };
        }

        readonly Dictionary<int, ConnState> _states = new Dictionary<int, ConnState>();
        ConnState Conn(WsConnection c)
        {
            lock (_states)
            {
                ConnState s;
                if (!_states.TryGetValue(c.Id, out s)) _states[c.Id] = s = new ConnState { Tokens = _game.Config.InputsPerSecond };
                return s;
            }
        }

        void OnMessage(WsConnection c, string text)
        {
            ConnState st = Conn(c);
            // balde de fichas: ~40 mensagens/s; abuso contínuo derruba a conexão
            DateTime now = DateTime.UtcNow;
            st.Tokens = Math.Min(_game.Config.InputsPerSecond, st.Tokens + (now - st.Last).TotalSeconds * _game.Config.InputsPerSecond);
            st.Last = now;
            if (st.Tokens < 1) { if (++st.Strikes > 200) c.Close(1008); return; }
            st.Tokens -= 1;

            Dictionary<string, object> m;
            try { m = Json.Obj(Json.Parse(text)); }
            catch (FormatException) { c.Close(1007); return; }
            if (m == null) { c.Close(1007); return; }
            string t = Json.Str(Json.Get(m, "t"), "");

            if (c.AccountId == null)
            {
                if (t != "register" && t != "login" && t != "resume") { Reply(c, false, "NotLoggedIn", null, null); return; }
                if (++st.AuthAttempts > 10) { c.Close(1008); return; }
                if (Json.Int(Json.Get(m, "pv"), 0) != ProtocolVersion) { Reply(c, false, "OldClient", null, null); return; }
                AuthResult r;
                if (t == "register") r = _accounts.Register(Json.Str(Json.Get(m, "name")), Json.Str(Json.Get(m, "pass")), c.RemoteIp);
                else if (t == "login") r = _accounts.Login(Json.Str(Json.Get(m, "name")), Json.Str(Json.Get(m, "pass")), c.RemoteIp);
                else r = _accounts.Resume(Json.Str(Json.Get(m, "token")), c.RemoteIp);
                if (r.Code != AuthCode.Ok) { Reply(c, false, r.Code.ToString(), null, null); return; }
                c.AccountId = r.Account.Id;
                Reply(c, true, null, r.Account.Name, r.Token);
                _game.EnqueueEnter(c, r.Account.Id, r.Account.Name);
                return;
            }
            if (t == "logout") { _accounts.Logout(Json.Str(Json.Get(m, "token"))); c.Close(1000); return; }
            _game.EnqueueMessage(c, m);
        }

        static void Reply(WsConnection c, bool ok, string code, string name, string token)
        {
            StringBuilder sb = new StringBuilder(160);
            sb.Append("{\"t\":\"auth\",\"ok\":").Append(ok ? "true" : "false");
            if (code != null) { sb.Append(",\"code\":"); Json.WriteString(sb, code); }
            if (name != null) { sb.Append(",\"name\":"); Json.WriteString(sb, name); }
            if (token != null) { sb.Append(",\"token\":"); Json.WriteString(sb, token); }
            sb.Append('}');
            c.Send(sb.ToString());
        }

        public void Forget(WsConnection c) { lock (_states) _states.Remove(c.Id); }
    }
}
