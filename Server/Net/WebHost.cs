using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace Nexoria.Server.Net
{
    /// <summary>
    /// Servidor HTTP mínimo (arquivos do cliente web) + WebSocket RFC 6455 em /ws, sobre TcpListener.
    /// Não usa HttpListener para não exigir permissão de administrador no Windows.
    /// </summary>
    public sealed class WebHost
    {
        public const int MaxHeaderBytes = 8192;
        public const int MaxMessageBytes = 16 * 1024;
        const string WsGuid = "258EAFA5-E914-47DA-95CA-C5AB0DC85B11";

        readonly string _webRoot;
        TcpListener _listener;
        Thread _acceptThread;
        volatile bool _running;

        public long BytesIn, BytesOut, MessagesIn, MessagesOut;

        /// <summary>Chamado na thread de leitura da conexão.</summary>
        public Action<WsConnection> OnOpen;
        public Action<WsConnection, string> OnMessage;
        public Action<WsConnection> OnClose;
        /// <summary>Texto colocado no lugar de &lt;!--NX_SERVER--&gt; no index.html.</summary>
        public string IndexInjection = "<script>window.NX_SERVER=1</script>";

        public WebHost(string webRoot)
        {
            _webRoot = webRoot == null ? null : Path.GetFullPath(webRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        }

        public int Port { get; private set; }

        public void Start(IPAddress address, int port)
        {
            _listener = new TcpListener(address, port);
            _listener.Start(512);
            Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            _running = true;
            _acceptThread = new Thread(AcceptLoop) { IsBackground = true, Name = "accept" };
            _acceptThread.Start();
        }

        public void Stop()
        {
            _running = false;
            try { _listener.Stop(); } catch { }
        }

        void AcceptLoop()
        {
            while (_running)
            {
                TcpClient c;
                try { c = _listener.AcceptTcpClient(); }
                catch { if (!_running) return; Thread.Sleep(10); continue; }
                Thread t = new Thread(() => Handle(c)) { IsBackground = true, Name = "conn" };
                t.Start();
            }
        }

        void Handle(TcpClient client)
        {
            bool handedToWriter = false;
            try
            {
                client.NoDelay = true;
                client.ReceiveTimeout = 15000;
                NetworkStream stream = client.GetStream();
                Request req = ReadRequest(stream);
                if (req == null) return;
                string upgrade;
                if (req.Path == "/ws" && req.Headers.TryGetValue("upgrade", out upgrade) && upgrade.ToLowerInvariant() == "websocket")
                    handedToWriter = RunWebSocket(client, stream, req);
                else
                    ServeFile(stream, req);
            }
            catch (IOException) { }
            catch (SocketException) { }
            catch (ObjectDisposedException) { }
            catch (Exception e) { Console.Error.WriteLine("[http] " + e.Message); }
            finally
            {
                // WebSocket aberto: quem fecha o socket é a thread de escrita, depois de mandar o quadro de fechamento.
                if (!handedToWriter) { try { client.Close(); } catch { } }
            }
        }

        sealed class Request
        {
            public string Method, Path, RemoteIp;
            public Dictionary<string, string> Headers = new Dictionary<string, string>();
        }

        Request ReadRequest(NetworkStream s)
        {
            byte[] buf = new byte[MaxHeaderBytes];
            int len = 0;
            while (true)
            {
                if (len >= buf.Length) { WriteSimple(s, 431, "text/plain", "cabecalho grande demais"); return null; }
                int n = s.Read(buf, len, buf.Length - len);
                if (n <= 0) return null;
                len += n;
                Interlocked.Add(ref BytesIn, n);
                int end = IndexOfHeaderEnd(buf, len);
                if (end >= 0) break;
            }
            string text = Encoding.ASCII.GetString(buf, 0, len);
            string[] lines = text.Split(new[] { "\r\n" }, StringSplitOptions.None);
            string[] first = lines[0].Split(' ');
            if (first.Length < 3) { WriteSimple(s, 400, "text/plain", "requisicao invalida"); return null; }
            Request r = new Request { Method = first[0], Path = first[1] };
            for (int i = 1; i < lines.Length; i++)
            {
                if (lines[i].Length == 0) break;
                int c = lines[i].IndexOf(':');
                if (c <= 0) continue;
                r.Headers[lines[i].Substring(0, c).Trim().ToLowerInvariant()] = lines[i].Substring(c + 1).Trim();
            }
            return r;
        }

        static int IndexOfHeaderEnd(byte[] b, int len)
        {
            for (int i = 3; i < len; i++)
                if (b[i] == '\n' && b[i - 1] == '\r' && b[i - 2] == '\n' && b[i - 3] == '\r') return i;
            return -1;
        }

        // ------------------------------------------------------------ arquivos
        static readonly Dictionary<string, string> Types = new Dictionary<string, string>
        {
            { ".html", "text/html; charset=utf-8" }, { ".js", "text/javascript; charset=utf-8" },
            { ".mjs", "text/javascript; charset=utf-8" }, { ".css", "text/css; charset=utf-8" },
            { ".json", "application/json; charset=utf-8" }, { ".png", "image/png" }, { ".svg", "image/svg+xml" },
            { ".ico", "image/x-icon" }, { ".txt", "text/plain; charset=utf-8" }, { ".webmanifest", "application/manifest+json" },
        };

        void ServeFile(NetworkStream s, Request req)
        {
            if (req.Method != "GET" && req.Method != "HEAD") { WriteSimple(s, 405, "text/plain", "metodo nao permitido"); return; }
            if (_webRoot == null) { WriteSimple(s, 404, "text/plain", "sem cliente web"); return; }
            string path = req.Path;
            int q = path.IndexOf('?');
            if (q >= 0) path = path.Substring(0, q);
            string rel;
            try { rel = Uri.UnescapeDataString(path); } catch { WriteSimple(s, 400, "text/plain", "caminho invalido"); return; }
            if (rel.IndexOf('\0') >= 0 || rel.Contains("..") || rel.Contains("\\") || rel.Contains(":")) { WriteSimple(s, 400, "text/plain", "caminho invalido"); return; }
            if (rel.EndsWith("/")) rel += "index.html";
            string full = Path.GetFullPath(Path.Combine(_webRoot, rel.TrimStart('/').Replace('/', Path.DirectorySeparatorChar)));
            if (!full.StartsWith(_webRoot, StringComparison.Ordinal) || !File.Exists(full)) { WriteSimple(s, 404, "text/plain", "nao encontrado"); return; }
            string ext = Path.GetExtension(full).ToLowerInvariant();
            string type;
            if (!Types.TryGetValue(ext, out type)) { WriteSimple(s, 404, "text/plain", "tipo nao servido"); return; }
            byte[] body = File.ReadAllBytes(full);
            if (Path.GetFileName(full) == "index.html")
                body = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(body).Replace("<!--NX_SERVER-->", IndexInjection));
            WriteResponse(s, 200, type, body, req.Method == "HEAD");
        }

        void WriteSimple(Stream s, int code, string type, string text) { WriteResponse(s, code, type, Encoding.UTF8.GetBytes(text), false); }

        void WriteResponse(Stream s, int code, string type, byte[] body, bool headOnly)
        {
            string reason = code == 200 ? "OK" : code == 404 ? "Not Found" : code == 405 ? "Method Not Allowed" : code == 431 ? "Request Header Fields Too Large" : "Bad Request";
            string head = "HTTP/1.1 " + code + " " + reason + "\r\nContent-Type: " + type + "\r\nContent-Length: " + body.Length
                        + "\r\nCache-Control: no-cache\r\nX-Content-Type-Options: nosniff\r\nReferrer-Policy: no-referrer\r\nConnection: close\r\n\r\n";
            byte[] h = Encoding.ASCII.GetBytes(head);
            s.Write(h, 0, h.Length);
            if (!headOnly) s.Write(body, 0, body.Length);
            Interlocked.Add(ref BytesOut, h.Length + (headOnly ? 0 : body.Length));
        }

        // ------------------------------------------------------------ WebSocket
        bool RunWebSocket(TcpClient client, NetworkStream s, Request req)
        {
            string key, version, origin, host;
            req.Headers.TryGetValue("sec-websocket-key", out key);
            req.Headers.TryGetValue("sec-websocket-version", out version);
            if (string.IsNullOrEmpty(key) || version != "13") { WriteSimple(s, 400, "text/plain", "websocket invalido"); return false; }
            // Navegador em outro site não pode abrir a conexão (sem cabeçalho Origin = cliente nativo/bot).
            if (req.Headers.TryGetValue("origin", out origin) && req.Headers.TryGetValue("host", out host))
            {
                Uri o;
                if (!Uri.TryCreate(origin, UriKind.Absolute, out o) || !string.Equals(o.Authority, host, StringComparison.OrdinalIgnoreCase))
                { WriteSimple(s, 400, "text/plain", "origem recusada"); return false; }
            }
            string accept;
            using (SHA1 sha = SHA1.Create()) accept = Convert.ToBase64String(sha.ComputeHash(Encoding.ASCII.GetBytes(key + WsGuid)));
            byte[] resp = Encoding.ASCII.GetBytes("HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: " + accept + "\r\n\r\n");
            s.Write(resp, 0, resp.Length);

            client.ReceiveTimeout = 60000;   // o cliente manda entrada ou ping bem antes disso
            WsConnection conn = new WsConnection(this, client, s, ((IPEndPoint)client.Client.RemoteEndPoint).Address.ToString());
            conn.StartWriter();
            if (OnOpen != null) OnOpen(conn);
            try
            {
                MemoryStream fragments = null;
                while (true)
                {
                    WsFrame f = WsCodec.ReadFrame(s, MaxMessageBytes);
                    Interlocked.Add(ref BytesIn, f.WireBytes);
                    if (!f.Masked) { conn.Close(1002); break; }
                    if (f.Opcode == 8) { conn.Close(1000); break; }
                    if (f.Opcode == 9) { conn.SendFrame(WsCodec.Encode(10, f.Payload)); continue; }
                    if (f.Opcode == 10) continue;
                    if (f.Opcode == 2) { conn.Close(1003); break; }
                    if (f.Opcode == 1 || f.Opcode == 0)
                    {
                        if (f.Opcode == 1 && f.Fin) { Deliver(conn, f.Payload); continue; }
                        if (f.Opcode == 1) fragments = new MemoryStream();
                        if (fragments == null) { conn.Close(1002); break; }
                        fragments.Write(f.Payload, 0, f.Payload.Length);
                        if (fragments.Length > MaxMessageBytes) { conn.Close(1009); break; }
                        if (f.Fin) { Deliver(conn, fragments.ToArray()); fragments = null; }
                        continue;
                    }
                    conn.Close(1002);
                    break;
                }
            }
            catch (WsTooBigException e)
            {
                conn.Close(1009);
                // descarta o resto do quadro (até 1 MB) para o cliente receber o código de fechamento em vez de um reset
                try { if (e.Declared <= 1 << 20) WsCodec.Skip(s, e.Declared); } catch { }
            }
            catch (IOException) { }
            catch (SocketException) { }
            catch (ObjectDisposedException) { }
            finally
            {
                conn.MarkClosed();
                if (OnClose != null) OnClose(conn);
            }
            return true;
        }

        void Deliver(WsConnection conn, byte[] payload)
        {
            string text;
            try { text = new UTF8Encoding(false, true).GetString(payload); }
            catch (ArgumentException) { conn.Close(1007); return; }
            Interlocked.Increment(ref MessagesIn);
            if (OnMessage != null) OnMessage(conn, text);
        }
    }

    public sealed class WsTooBigException : IOException
    {
        public readonly long Declared;
        public WsTooBigException(long declared) : base("frame grande demais") { Declared = declared; }
    }

    public struct WsFrame
    {
        public bool Fin, Masked;
        public int Opcode, WireBytes;
        public byte[] Payload;
    }

    /// <summary>Codificação de quadros (testável sem rede).</summary>
    public static class WsCodec
    {
        public static WsFrame ReadFrame(Stream s, int maxPayload)
        {
            byte[] h = ReadExact(s, 2);
            WsFrame f = new WsFrame { Fin = (h[0] & 0x80) != 0, Opcode = h[0] & 0x0F, Masked = (h[1] & 0x80) != 0 };
            if ((h[0] & 0x70) != 0) throw new IOException("bits reservados");
            long len = h[1] & 0x7F;
            int wire = 2;
            if (len == 126) { byte[] e = ReadExact(s, 2); len = (e[0] << 8) | e[1]; wire += 2; }
            else if (len == 127)
            {
                byte[] e = ReadExact(s, 8); wire += 8;
                len = 0;
                for (int i = 0; i < 8; i++) len = (len << 8) | e[i];
            }
            if (len < 0 || len > maxPayload) throw new WsTooBigException(len < 0 ? long.MaxValue : len + (f.Masked ? 4 : 0));
            if (f.Opcode >= 8 && (len > 125 || !f.Fin)) throw new IOException("controle inválido");
            byte[] mask = f.Masked ? ReadExact(s, 4) : null;
            if (f.Masked) wire += 4;
            byte[] p = ReadExact(s, (int)len);
            if (mask != null) for (int i = 0; i < p.Length; i++) p[i] ^= mask[i & 3];
            f.Payload = p;
            f.WireBytes = wire + p.Length;
            return f;
        }

        /// <summary>Quadro do servidor (sem máscara, FIN).</summary>
        public static byte[] Encode(int opcode, byte[] payload)
        {
            int n = payload.Length;
            int head = n < 126 ? 2 : n <= 0xFFFF ? 4 : 10;
            byte[] b = new byte[head + n];
            b[0] = (byte)(0x80 | opcode);
            if (n < 126) b[1] = (byte)n;
            else if (n <= 0xFFFF) { b[1] = 126; b[2] = (byte)(n >> 8); b[3] = (byte)n; }
            else { b[1] = 127; for (int i = 0; i < 8; i++) b[2 + i] = (byte)((long)n >> (56 - 8 * i)); }
            Buffer.BlockCopy(payload, 0, b, head, n);
            return b;
        }

        /// <summary>Quadro de cliente (com máscara) — usado nos testes.</summary>
        public static byte[] EncodeMasked(int opcode, byte[] payload, byte[] mask, bool fin = true)
        {
            byte[] plain = Encode(opcode, payload);
            int head = plain.Length - payload.Length;
            byte[] b = new byte[plain.Length + 4];
            Buffer.BlockCopy(plain, 0, b, 0, head);
            if (!fin) b[0] &= 0x7F;
            b[1] |= 0x80;
            Buffer.BlockCopy(mask, 0, b, head, 4);
            for (int i = 0; i < payload.Length; i++) b[head + 4 + i] = (byte)(payload[i] ^ mask[i & 3]);
            return b;
        }

        public static void Skip(Stream s, long n)
        {
            byte[] b = new byte[8192];
            while (n > 0)
            {
                int r = s.Read(b, 0, (int)Math.Min(b.Length, n));
                if (r <= 0) return;
                n -= r;
            }
        }

        static byte[] ReadExact(Stream s, int n)
        {
            byte[] b = new byte[n];
            int got = 0;
            while (got < n)
            {
                int r = s.Read(b, got, n - got);
                if (r <= 0) throw new EndOfStreamException();
                got += r;
            }
            return b;
        }
    }

    /// <summary>Uma conexão WebSocket. Envio por fila + thread própria: cliente lento não trava o jogo.
    /// Durante o passo do jogo as mensagens só entram na fila; ao fim do passo cada conexão é acordada uma vez
    /// (FlushDeferred) e a thread de escrita junta tudo num único write. Mesmos quadros WebSocket, bem menos trocas de thread e pacotes.</summary>
    public sealed class WsConnection
    {
        public const int MaxQueued = 256;
        static int _nextId;

        [ThreadStatic] static List<WsConnection> _deferred;
        /// <summary>Liga o modo "acordar só no fim" para a thread atual (a do jogo, durante o passo).</summary>
        public static void BeginDeferred() { if (_deferred == null) _deferred = new List<WsConnection>(256); _deferring = true; }
        [ThreadStatic] static bool _deferring;
        /// <summary>Acorda uma vez cada conexão que recebeu mensagens desde BeginDeferred.</summary>
        public static void FlushDeferred()
        {
            _deferring = false;
            if (_deferred == null) return;
            foreach (WsConnection c in _deferred) { c._pendingWake = 0; c.Wake(); }
            _deferred.Clear();
        }

        readonly WebHost _host;
        readonly TcpClient _client;
        readonly Stream _stream;
        readonly ConcurrentQueue<object> _queue = new ConcurrentQueue<object>();   // string (texto) ou byte[] (quadro pronto)
        readonly SemaphoreSlim _signal = new SemaphoreSlim(0);
        int _count, _wakePending, _pendingWake, _closed, _completed;
        byte[] _buf = new byte[16384];

        public readonly int Id = Interlocked.Increment(ref _nextId);
        public readonly string RemoteIp;
        /// <summary>Dados do jogo ligados a esta conexão (só a thread do jogo mexe).</summary>
        public object Tag;
        /// <summary>Conta autenticada (escrita pela thread da conexão antes de entrar no mundo).</summary>
        public volatile string AccountId;
        public bool IsOpen { get { return _closed == 0; } }

        internal WsConnection(WebHost host, TcpClient client, Stream stream, string ip)
        {
            _host = host; _client = client; _stream = stream; RemoteIp = ip;
        }

        internal void StartWriter()
        {
            new Thread(WriteLoop) { IsBackground = true, Name = "ws-write" }.Start();
        }

        void Wake()
        {
            if (Interlocked.CompareExchange(ref _wakePending, 1, 0) == 0) _signal.Release();
        }

        void Enqueue(object item)
        {
            _queue.Enqueue(item);
            Interlocked.Increment(ref _count);
            if (_deferring) { if (_pendingWake == 0) { _pendingWake = 1; _deferred.Add(this); } }
            else Wake();
        }

        void WriteLoop()
        {
            try
            {
                bool stop = false;
                while (!stop)
                {
                    _signal.Wait();
                    Interlocked.Exchange(ref _wakePending, 0);
                    int used = 0;
                    object item;
                    while (_queue.TryDequeue(out item))
                    {
                        Interlocked.Decrement(ref _count);
                        // texto vira quadro aqui, fora da thread do jogo (usa os outros núcleos)
                        byte[] frame = item as byte[] ?? WsCodec.Encode(1, Encoding.UTF8.GetBytes((string)item));
                        if (used + frame.Length > _buf.Length) Array.Resize(ref _buf, Math.Max(_buf.Length * 2, used + frame.Length));
                        Buffer.BlockCopy(frame, 0, _buf, used, frame.Length);
                        used += frame.Length;
                        if ((frame[0] & 0x0F) == 8) { stop = true; break; }
                    }
                    if (used > 0)
                    {
                        _stream.Write(_buf, 0, used);   // um write por despertar: menos chamadas ao sistema e pacotes
                        Interlocked.Add(ref _host.BytesOut, used);
                        if (_buf.Length > 262144 && used < 65536) _buf = new byte[16384];   // não segura memória depois de um pico
                    }
                    if (Volatile.Read(ref _completed) != 0 && _queue.IsEmpty) stop = true;
                }
            }
            catch { }
            finally
            {
                MarkClosed();
                try { _client.Close(); } catch { }
            }
        }

        public void Send(string text)
        {
            if (_closed != 0) return;
            if (Volatile.Read(ref _count) >= MaxQueued) { Close(1008); return; }   // não acompanha: desconecta
            Enqueue(text);
            Interlocked.Increment(ref _host.MessagesOut);
        }

        internal void SendFrame(byte[] frame)
        {
            if (_closed != 0) return;
            if (Volatile.Read(ref _count) >= MaxQueued) { Close(1008); return; }   // não acompanha: desconecta
            Enqueue(frame);
        }

        /// <summary>Envia o quadro de fechamento e encerra depois de esvaziar a fila.</summary>
        public void Close(int code)
        {
            if (Interlocked.CompareExchange(ref _closed, 1, 0) != 0) return;
            _queue.Enqueue(WsCodec.Encode(8, new[] { (byte)(code >> 8), (byte)code }));
            Interlocked.Increment(ref _count);
            Volatile.Write(ref _completed, 1);
            Wake();   // fechamento nunca espera o fim do passo
        }

        internal void MarkClosed()
        {
            Interlocked.Exchange(ref _closed, 1);
            Volatile.Write(ref _completed, 1);
            Wake();
        }
    }
}
