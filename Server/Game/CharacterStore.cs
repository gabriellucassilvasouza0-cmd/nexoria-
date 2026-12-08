using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using Nexoria.Server.Auth;

namespace Nexoria.Server.Game
{
    /// <summary>Onde os personagens ficam. Hoje: arquivos JSON. Depois: PostgreSQL sem mudar o jogo.</summary>
    public interface ICharacterStore
    {
        string Load(string accountId);
        void Save(string accountId, string json);
        void Flush();
    }

    /// <summary>
    /// Um arquivo por conta. A gravação vai para uma fila e uma thread própria (não trava o jogo).
    /// Leitura devolve a última versão pedida, mesmo que ainda esteja na fila.
    /// </summary>
    public sealed class FileCharacterStore : ICharacterStore
    {
        readonly string _dir;
        readonly BlockingCollection<KeyValuePair<string, string>> _queue = new BlockingCollection<KeyValuePair<string, string>>();
        readonly ConcurrentDictionary<string, string> _pending = new ConcurrentDictionary<string, string>();
        readonly Thread _writer;
        int _inFlight;
        public long Writes;

        public FileCharacterStore(string dataDir)
        {
            _dir = Path.Combine(dataDir, "characters");
            Directory.CreateDirectory(_dir);
            _writer = new Thread(WriteLoop) { IsBackground = true, Name = "save-writer" };
            _writer.Start();
        }

        string PathFor(string accountId)
        {
            foreach (char c in accountId) if (!char.IsLetterOrDigit(c)) throw new ArgumentException("id inválido");
            return Path.Combine(_dir, accountId + ".json");
        }

        public string Load(string accountId)
        {
            string p;
            if (_pending.TryGetValue(accountId, out p)) return p;
            string path = PathFor(accountId);
            return File.Exists(path) ? File.ReadAllText(path, Encoding.UTF8) : null;
        }

        public void Save(string accountId, string json)
        {
            PathFor(accountId);
            _pending[accountId] = json;
            Interlocked.Increment(ref _inFlight);
            _queue.Add(new KeyValuePair<string, string>(accountId, json));
        }

        void WriteLoop()
        {
            foreach (KeyValuePair<string, string> kv in _queue.GetConsumingEnumerable())
            {
                try
                {
                    AtomicFile.Write(PathFor(kv.Key), kv.Value);
                    Interlocked.Increment(ref Writes);
                    string cur;
                    if (_pending.TryGetValue(kv.Key, out cur) && ReferenceEquals(cur, kv.Value))
                        ((ICollection<KeyValuePair<string, string>>)_pending).Remove(new KeyValuePair<string, string>(kv.Key, kv.Value));
                }
                catch (Exception e) { Console.Error.WriteLine("[save] falhou " + kv.Key + ": " + e.Message); }
                finally { Interlocked.Decrement(ref _inFlight); }
            }
        }

        /// <summary>Espera a fila esvaziar (desligamento do servidor).</summary>
        public void Flush()
        {
            for (int i = 0; i < 600 && Volatile.Read(ref _inFlight) > 0; i++) Thread.Sleep(10);
        }
    }
}
