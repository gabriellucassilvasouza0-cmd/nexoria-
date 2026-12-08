using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Nexoria.Core;
using Nexoria.Server.Auth;
using Nexoria.Server.Game;
using Nexoria.Server.Net;

/// <summary>Testes do servidor sem rede: quadros WebSocket, senhas, contas, sessões e gravação.</summary>
public static class ServerTests
{
    static int _checks, _fails;
    static void Check(bool ok, string name)
    {
        _checks++;
        if (!ok) { _fails++; Console.WriteLine("FALHA: " + name); }
    }

    public static int Main()
    {
        Frames();
        Passwords();
        Accounts();
        Store();
        Console.WriteLine("Servidor: " + _checks + " verificações, " + _fails + " falhas.");
        return _fails == 0 ? 0 : 1;
    }

    static void Frames()
    {
        byte[] mask = { 1, 2, 3, 4 };
        foreach (int size in new[] { 0, 5, 125, 126, 1000, 65535, 65536 })
        {
            byte[] payload = new byte[size];
            for (int i = 0; i < size; i++) payload[i] = (byte)(i * 7);
            WsFrame f = WsCodec.ReadFrame(new MemoryStream(WsCodec.EncodeMasked(1, payload, mask)), 70000);
            bool same = f.Payload.Length == size && f.Masked && f.Fin && f.Opcode == 1;
            for (int i = 0; same && i < size; i++) same = f.Payload[i] == payload[i];
            Check(same, "quadro com máscara de " + size + " bytes decodifica igual");
        }
        bool tooBig = false;
        try { WsCodec.ReadFrame(new MemoryStream(WsCodec.EncodeMasked(1, new byte[20000], mask)), WebHost.MaxMessageBytes); }
        catch (WsTooBigException) { tooBig = true; }
        Check(tooBig, "quadro acima de 16 KB é recusado antes de alocar");
        byte[] huge = { 0x81, 0xFF, 0x7F, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF };
        bool hugeRejected = false;
        try { WsCodec.ReadFrame(new MemoryStream(huge), WebHost.MaxMessageBytes); } catch (WsTooBigException) { hugeRejected = true; }
        Check(hugeRejected, "tamanho declarado absurdo (2^63) recusado");
        bool ctrl = false;
        try { WsCodec.ReadFrame(new MemoryStream(WsCodec.EncodeMasked(9, new byte[10], mask, false)), 1000); } catch (IOException) { ctrl = true; }
        Check(ctrl, "ping fragmentado recusado");
        byte[] srv = WsCodec.Encode(1, Encoding.UTF8.GetBytes("olá"));
        Check(srv[0] == 0x81 && (srv[1] & 0x80) == 0 && srv[1] == 4, "quadro do servidor sem máscara e com FIN");
    }

    static void Passwords()
    {
        string h = PasswordHasher.Hash("minha senha boa");
        Check(h.StartsWith("pbkdf2-sha256$100000$") && !h.Contains("minha senha"), "hash PBKDF2-SHA256, sem a senha no texto");
        Check(PasswordHasher.Verify("minha senha boa", h), "senha certa confere");
        Check(!PasswordHasher.Verify("minha senha boA", h), "senha errada não confere");
        Check(PasswordHasher.Hash("x1234567") != PasswordHasher.Hash("x1234567"), "sal aleatório (mesma senha, hashes diferentes)");
        Check(!PasswordHasher.Verify("x", "lixo") && !PasswordHasher.Verify("x", "pbkdf2-sha256$1$a$b"), "hash malformado ou fraco é recusado");
    }

    static string TempDir()
    {
        string d = Path.Combine(Path.GetTempPath(), "nx-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(d);
        return d;
    }

    static void Accounts()
    {
        string dir = TempDir();
        long now = 1000000;
        AccountService s = new AccountService(dir) { Clock = () => now, MaxRegistrationsPerIpHour = 3 };
        Check(s.Register("ab", "12345678", "1.1.1.1").Code == AuthCode.BadName, "nome curto recusado");
        Check(s.Register("nome com espaço", "12345678", "1.1.1.1").Code == AuthCode.BadName, "nome com espaço recusado");
        Check(s.Register("Mestre", "1234567", "1.1.1.1").Code == AuthCode.BadPassword, "senha com menos de 8 recusada");
        AuthResult r = s.Register("Mestre", "senha-boa-1", "1.1.1.1");
        Check(r.Code == AuthCode.Ok && r.Token != null && r.Token.Length >= 40, "cadastro devolve token");
        Check(s.Register("mestre", "outra-senha", "1.1.1.1").Code == AuthCode.NameTaken, "nome repetido (sem diferenciar maiúsculas) recusado");
        Check(s.Login("MESTRE", "senha-boa-1", "2.2.2.2").Code == AuthCode.Ok, "login sem diferenciar maiúsculas");
        Check(s.Resume(r.Token, "3.3.3.3").Account.Name == "Mestre", "token volta para a mesma conta (outro aparelho)");
        Check(s.Resume("token-falso", "3.3.3.3").Code == AuthCode.BadToken, "token falso recusado");

        string raw = File.ReadAllText(Path.Combine(dir, "sessions.json")) + File.ReadAllText(Path.Combine(dir, "accounts.json"));
        Check(!raw.Contains(r.Token) && !raw.Contains("senha-boa-1"), "disco não guarda token nem senha em texto");

        for (int i = 0; i < 10; i++) s.Login("Mestre", "errada" + i + "xx", "9.9.9.9");
        Check(s.Login("Mestre", "senha-boa-1", "9.9.9.9").Code == AuthCode.TooManyAttempts, "10 erros em 5 min bloqueiam o IP");
        Check(s.Login("Mestre", "senha-boa-1", "8.8.8.8").Code == AuthCode.TooManyAttempts, "e também a conta atacada");
        now += 301;
        Check(s.Login("Mestre", "senha-boa-1", "9.9.9.9").Code == AuthCode.Ok, "bloqueio acaba depois de 5 min");

        s.Register("Aaa1", "12345678", "5.5.5.5"); s.Register("Aaa2", "12345678", "5.5.5.5");
        Check(s.Register("Aaa3", "12345678", "5.5.5.5").Code == AuthCode.Ok && s.Register("Aaa4", "12345678", "5.5.5.5").Code == AuthCode.TooManyAttempts,
              "limite de cadastros por IP por hora");

        AccountService again = new AccountService(dir) { Clock = () => now };
        Check(again.Count == 4 && again.Login("mestre", "senha-boa-1", "1.1.1.1").Code == AuthCode.Ok, "contas recarregam do disco");
        Check(again.Resume(r.Token, "1.1.1.1").Code == AuthCode.Ok, "sessões recarregam do disco");
        again.Logout(r.Token);
        Check(again.Resume(r.Token, "1.1.1.1").Code == AuthCode.BadToken, "sair invalida o token");
        now += AccountService.SessionDays * 86400L + 1;
        AuthResult fresh = again.Login("mestre", "senha-boa-1", "1.1.1.1");
        now += AccountService.SessionDays * 86400L + 1;
        Check(again.Resume(fresh.Token, "1.1.1.1").Code == AuthCode.BadToken, "token expira em 30 dias");
    }

    static void Store()
    {
        string dir = TempDir();
        FileCharacterStore st = new FileCharacterStore(dir);
        st.Save("abc123", "{\"x\":1}");
        st.Save("abc123", "{\"x\":2}");
        Check(st.Load("abc123") == "{\"x\":2}", "leitura devolve a última versão mesmo antes de gravar");
        st.Flush();
        Check(new FileCharacterStore(dir).Load("abc123") == "{\"x\":2}", "gravado no disco na ordem certa");
        bool rejected = false;
        try { st.Save("../fora", "{}"); } catch (ArgumentException) { rejected = true; }
        Check(rejected, "id de conta com caminho é recusado");
        Check(st.Load("naoexiste1") == null, "conta sem personagem devolve null");
    }
}
