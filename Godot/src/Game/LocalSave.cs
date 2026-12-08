using System;
using System.IO;
using System.Text;
using Godot;
using Nexoria.Core;

namespace Nexoria.GodotApp.Game
{
    /// <summary>
    /// Save do modo offline (JSON do SaveCodec, o mesmo formato da Unity e do servidor) em user://.
    /// Salva a cada 15 s, ao minimizar o app (Android) e ao fechar. Escrita atômica: arquivo temporário e troca.
    /// O arquivo NÃO é confiável: ao sincronizar online, o servidor só aceita ganhos dentro dos limites (OfflineSync).
    /// </summary>
    public partial class LocalSave : Node
    {
        const string FileName = "nexoria-offline.json";
        PlayerState _state;
        float _timer;

        public static string PathOnDevice { get { return System.IO.Path.Combine(ProjectSettings.GlobalizePath("user://"), FileName); } }

        public static PlayerState TryLoad(RaceCatalog races, ItemCatalog items, IRandomSource rng)
        {
            try
            {
                if (!File.Exists(PathOnDevice)) return null;
                return SaveCodec.Restore(Nexoria.Core.Json.Parse(File.ReadAllText(PathOnDevice, Encoding.UTF8)), races, items, rng);
            }
            catch (Exception e)
            {
                GD.PushWarning("[Nexoria] save local ignorado: " + e.Message);
                return null;
            }
        }

        public void Bind(PlayerState state) { _state = state; }

        public override void _Process(double delta)
        {
            _timer += (float)delta;
            if (_timer >= 15f) { _timer = 0f; SaveNow(); }
        }

        public override void _Notification(int what)
        {
            if (what == (int)NotificationApplicationPaused || what == (int)NotificationWMCloseRequest || what == (int)NotificationApplicationFocusOut) SaveNow();
        }

        public void SaveNow()
        {
            if (_state == null) return;
            try
            {
                string tmp = PathOnDevice + ".tmp";
                File.WriteAllText(tmp, Nexoria.Core.Json.Serialize(SaveCodec.Capture(_state)), new UTF8Encoding(false));
                if (File.Exists(PathOnDevice)) File.Delete(PathOnDevice);
                File.Move(tmp, PathOnDevice);
            }
            catch (Exception e) { GD.PushWarning("[Nexoria] não consegui salvar: " + e.Message); }
        }

        /// <summary>Apaga o save deste aparelho (botão "começar de novo").</summary>
        public static void Delete() { try { if (File.Exists(PathOnDevice)) File.Delete(PathOnDevice); } catch (Exception) { } }
    }
}
