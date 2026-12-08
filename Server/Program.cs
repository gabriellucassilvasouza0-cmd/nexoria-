using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading;
using Nexoria.Server.Auth;
using Nexoria.Server.Game;
using Nexoria.Server.Net;

namespace Nexoria.Server
{
    /// <summary>
    /// Nexoria.Server.exe [--port 8080] [--web caminho] [--data caminho] [--max-registrations-per-ip-hour N]
    /// Roda no Windows sem instalar nada (.NET Framework 4.8 já vem no Windows 10/11) e no Linux com Mono.
    /// </summary>
    public static class Program
    {
        public static int Main(string[] args)
        {
            try { Console.OutputEncoding = new System.Text.UTF8Encoding(false); } catch { }
            Dictionary<string, string> a = ParseArgs(args);
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            int port = a.ContainsKey("port") ? int.Parse(a["port"]) : 8080;
            string web = a.ContainsKey("web") ? a["web"] : Path.Combine(baseDir, "web");
            string data = a.ContainsKey("data") ? a["data"] : Path.Combine(baseDir, "dados");
            string bind = a.ContainsKey("bind") ? a["bind"] : "0.0.0.0";

            AccountService accounts = new AccountService(data);
            if (a.ContainsKey("max-registrations-per-ip-hour")) accounts.MaxRegistrationsPerIpHour = int.Parse(a["max-registrations-per-ip-hour"]);
            FileCharacterStore store = new FileCharacterStore(data);
            GameServer game = new GameServer(new ServerConfig(), store, Environment.TickCount);
            game.LoadMarket(Path.Combine(data, "mercado.json"));
            game.DataDir = data; game.Accounts = accounts; game.LoadGuilds();
            string adminsPath = Path.Combine(data, "admins.txt");   // contas do criador: uma por linha (nunca no código)
            if (!File.Exists(adminsPath)) File.WriteAllText(adminsPath, "# Coloque aqui o nome da sua conta (uma por linha) para liberar o painel do criador.\n");
            foreach (string line in File.ReadAllLines(adminsPath)) if (line.Trim().Length > 0 && !line.TrimStart().StartsWith("#")) game.Admins.Add(line.Trim());
            string keyPath = Path.Combine(data, "segredo.key");   // gerado na primeira vez; guarde junto do backup dos dados
            if (!File.Exists(keyPath)) { byte[] k = new byte[32]; using (var rng = System.Security.Cryptography.RandomNumberGenerator.Create()) rng.GetBytes(k); File.WriteAllText(keyPath, Convert.ToBase64String(k)); }
            game.OfflineKey = Convert.FromBase64String(File.ReadAllText(keyPath).Trim());
            if (a.ContainsKey("evento-respawn-min")) game.EventDef.SetRespawn(float.Parse(a["evento-respawn-min"]) * 60f);
            WebHost host = new WebHost(Directory.Exists(web) ? web : null);
            game.Host = host;
            new Gateway(accounts, game).Attach(host);
            try { host.Start(IPAddress.Parse(bind), port); }
            catch (SocketException e)
            {
                Console.Error.WriteLine("Não consegui abrir a porta " + port + ": " + e.Message + " (outro programa usando? tente --port 8081)");
                return 1;
            }

            Console.WriteLine("Nexoria servidor — Fase 5");
            Console.WriteLine("Contas: " + accounts.Count + " · dados em " + Path.GetFullPath(data));
            Console.WriteLine("Neste PC:      http://localhost:" + host.Port + "/");
            foreach (string ip in LanAddresses()) Console.WriteLine("Celular (Wi-Fi): http://" + ip + ":" + host.Port + "/");
            if (!Directory.Exists(web)) Console.WriteLine("Aviso: pasta do cliente web não encontrada (" + web + ")");
            Console.WriteLine("Ctrl+C para desligar (salva todo mundo antes).");

            CancellationTokenSource stop = new CancellationTokenSource();
            Console.CancelKeyPress += (s, e) => { e.Cancel = true; stop.Cancel(); };
            Thread loop = new Thread(() => game.Run(stop.Token)) { Name = "game" };
            loop.Start();
            loop.Join();
            host.Stop();
            store.Flush();
            Console.WriteLine("Servidor desligado. Tudo salvo.");
            return 0;
        }

        static Dictionary<string, string> ParseArgs(string[] args)
        {
            Dictionary<string, string> d = new Dictionary<string, string>();
            for (int i = 0; i < args.Length; i++)
                if (args[i].StartsWith("--") && i + 1 < args.Length) { d[args[i].Substring(2)] = args[i + 1]; i++; }
            return d;
        }

        static List<string> LanAddresses()
        {
            List<string> l = new List<string>();
            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (UnicastIPAddressInformation u in ni.GetIPProperties().UnicastAddresses)
                        if (u.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(u.Address)) l.Add(u.Address.ToString());
                }
            }
            catch { }
            return l;
        }
    }
}
