using Godot;
using Nexoria.Core;

using Nexoria.GodotApp.Ui;

namespace Nexoria.GodotApp.Game
{
    /// <summary>
    /// Atalhos de TESTE. Só existem em build de depuração (OS.IsDebugBuild: editor e exportação "debug"); nunca na versão final.
    /// F5 +1 nível · F6 +25 joias da sua raça · F7 +100 rubis · F8 +5.000 ouro e materiais · F9 arma lendária · F10 nível 50.
    /// No online isto nunca roda no cliente: o servidor é a autoridade.
    /// </summary>
    public partial class DevCheats : Node
    {
        public PlayerBody Player;

        public override void _Input(InputEvent e)
        {
            InputEventKey k = e as InputEventKey;
            if (k == null || !k.Pressed || k.Echo || Player == null || Player.State == null) return;
            PlayerState s = Player.State;
            CharacterProfile p = s.Profile;
            switch (k.PhysicalKeycode)
            {
                case Key.F5: s.GrantXpAndGold(XpCurve.ToNext(p.Level) - p.Xp, 0); Say("+1 nível"); break;
                case Key.F6: s.Inventory.Add(s.Race.GemItemId, 25); Say("+25 joias"); break;
                case Key.F7: p.Wallet.Rubies += 100; Say("+100 rubis"); break;
                case Key.F8:
                    p.Wallet.Gold += 5000;
                    s.Inventory.Add(ItemIds.IronOre, 50);
                    s.Inventory.Add(ItemIds.MagicCrystal, 50);
                    Say("+5000 ouro e materiais");
                    break;
                case Key.F9:
                    string id = ItemIds.LegendaryWeapons[(int)(GD.Randi() % (uint)ItemIds.LegendaryWeapons.Length)];
                    s.Inventory.Add(id, 1);
                    Say("+" + Loc.ItemName(id));
                    break;
                case Key.F10:
                    while (p.Level < 50 && !p.XpLocked) s.GrantXpAndGold(XpCurve.ToNext(p.Level) - p.Xp, 0);
                    Say("nível " + p.Level);
                    break;
            }
        }

        static void Say(string text) { Hud.Toast("[TESTE] " + text); }
    }
}
