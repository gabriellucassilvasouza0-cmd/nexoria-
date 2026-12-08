using System;
using System.IO;
using System.Text;
using Nexoria.Core;
using UnityEngine;

namespace Nexoria.Gameplay
{
    /// <summary>
    /// Fase 7 — save local do modo offline (arquivo JSON no aparelho, formato do SaveCodec).
    /// Salva a cada 15 s, ao minimizar o app (Android) e ao fechar. Escrita atômica: arquivo temporário e troca.
    /// O arquivo NÃO é confiável: ao sincronizar com a conta online, o servidor só aceita ganhos dentro dos limites (OfflineSync).
    /// </summary>
    public sealed class LocalSave : MonoBehaviour
    {
        const string FileName = "nexoria-offline.json";
        PlayerState _state;
        float _timer;

        public static string PathOnDevice { get { return Path.Combine(Application.persistentDataPath, FileName); } }

        /// <summary>Carrega o personagem salvo (ou null se não houver ou estiver corrompido — aí começa um novo).</summary>
        public static PlayerState TryLoad(RaceCatalog races, ItemCatalog items, IRandomSource rng)
        {
            try
            {
                if (!File.Exists(PathOnDevice)) return null;
                return SaveCodec.Restore(Json.Parse(File.ReadAllText(PathOnDevice, Encoding.UTF8)), races, items, rng);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Nexoria] save local ignorado: " + e.Message);
                return null;
            }
        }

        public void Bind(PlayerState state) { _state = state; }

        void Update()
        {
            _timer += Time.unscaledDeltaTime;
            if (_timer >= 15f) { _timer = 0f; SaveNow(); }
        }

        void OnApplicationPause(bool paused) { if (paused) SaveNow(); }
        void OnApplicationQuit() { SaveNow(); }

        public void SaveNow()
        {
            if (_state == null) return;
            try
            {
                string tmp = PathOnDevice + ".tmp";
                File.WriteAllText(tmp, Json.Serialize(SaveCodec.Capture(_state)), new UTF8Encoding(false));
                if (File.Exists(PathOnDevice)) File.Delete(PathOnDevice);
                File.Move(tmp, PathOnDevice);
            }
            catch (Exception e) { Debug.LogWarning("[Nexoria] não consegui salvar: " + e.Message); }
        }
    }
}
