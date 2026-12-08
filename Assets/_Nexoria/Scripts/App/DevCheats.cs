#if UNITY_EDITOR || DEVELOPMENT_BUILD
using Nexoria.Core;
using Nexoria.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Nexoria.App
{
    /// <summary>
    /// Atalhos de TESTE. Só existem no Editor e em Development Build; não são compilados na versão final.
    /// F5 +1 nível · F6 +25 joias da sua raça · F7 +100 rubis · F8 +5.000 ouro e materiais · F9 arma lendária aleatória.
    /// No online (Fase 5) isto nunca roda no cliente: o servidor é a autoridade.
    /// </summary>
    public sealed class DevCheats : MonoBehaviour
    {
        public PlayerController Player;

        void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null || Player == null || Player.State == null) return;
            PlayerState s = Player.State;

            if (kb.f5Key.wasPressedThisFrame)
            {
                CharacterProfile p = s.Profile;
                s.GrantXpAndGold(XpCurve.ToNext(p.Level) - p.Xp, 0);
                Say("+1 nível");
            }
            if (kb.f6Key.wasPressedThisFrame) { s.Inventory.Add(s.Race.GemItemId, 25); Say("+25 joias"); }
            if (kb.f7Key.wasPressedThisFrame) { s.Profile.Wallet.Rubies += 100; Say("+100 rubis"); }
            if (kb.f8Key.wasPressedThisFrame)
            {
                s.Profile.Wallet.Gold += 5000;
                s.Inventory.Add(ItemIds.IronOre, 50);
                s.Inventory.Add(ItemIds.MagicCrystal, 50);
                Say("+5000 ouro e materiais");
            }
            if (kb.f9Key.wasPressedThisFrame)
            {
                string id = ItemIds.LegendaryWeapons[Random.Range(0, ItemIds.LegendaryWeapons.Length)];
                s.Inventory.Add(id, 1);
                Say("+" + Loc.ItemName(id));
            }
        }

        static void Say(string text) { HudController.Toast("[TESTE] " + text); }
    }
}
#endif
