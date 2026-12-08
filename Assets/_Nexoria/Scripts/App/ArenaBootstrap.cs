using System;
using System.Collections.Generic;
using Nexoria.Core;
using Nexoria.Gameplay;
using Nexoria.UI;
using UnityEngine;

namespace Nexoria.App
{
    /// <summary>
    /// Monta o protótipo em tempo de execução, só com primitivas: idioma, mundo contínuo (Reino Humano + Elficardia),
    /// jogador (PlayerState do Core), inimigos do mundo (com demoníacos), Boss de campo, missões, 6 masmorras, HUD e menus.
    /// Use o menu Nexoria → Criar cena do protótipo.
    /// </summary>
    public sealed class ArenaBootstrap : MonoBehaviour
    {
        void Start()
        {
            // Celular: gira sozinho entre vertical e horizontal; os botões de toque usam o lado menor da tela.
            Screen.autorotateToPortrait = true;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = true;
            Screen.autorotateToLandscapeRight = true;
            Screen.orientation = ScreenOrientation.AutoRotation;
            GraphicsQuality.LoadAndApply();   // Fase 8: Baixo/Médio/Alto salvo (celular começa no Baixo, 30 fps)
            LoadLanguage("pt-BR");

            WorldMap map = WorldMap.CreateDefault();
            List<string> problems = map.Validate();
            for (int i = 0; i < problems.Count; i++) Debug.LogError("Nexoria (mapa): " + problems[i]);

            if (UnityEngine.Object.FindFirstObjectByType<Light>() == null)
            {
                GameObject l = new GameObject("Luz");
                Light light = l.AddComponent<Light>();
                light.type = LightType.Directional;
                l.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            }
            Camera cam = Camera.main;
            if (cam == null)
            {
                GameObject cg = new GameObject("Main Camera");
                cg.tag = "MainCamera";
                cam = cg.AddComponent<Camera>();
            }
            cam.farClipPlane = 400f;

            WorldBuilder.Build(map);

            GameObject inputGo = new GameObject("Input");
            InputReader reader = inputGo.AddComponent<InputReader>();

            // Jogador: estado no Core (raça sorteada ao nascer), nasce na vila inicial do Reino Humano
            RaceCatalog races = RaceCatalog.CreateDefault();
            ItemCatalog items = ItemCatalog.CreateDefault(races);
            // Fase 7: continua o personagem salvo no aparelho; senão, nasce um novo (raça sorteada)
            SeededRandomSource rng0 = new SeededRandomSource(Environment.TickCount);
            PlayerState state = LocalSave.TryLoad(races, items, rng0) ?? PlayerState.CreateNew(races, items, rng0);
            gameObject.AddComponent<LocalSave>().Bind(state);

            Vector3 spawn = new Vector3(map.SpawnX, 1.05f, map.SpawnZ);
            GameObject playerGo = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            playerGo.name = "Jogador";
            UnityEngine.Object.Destroy(playerGo.GetComponent<Collider>());   // o CharacterController faz o papel do colisor
            playerGo.transform.position = spawn;
            playerGo.GetComponent<Renderer>().material.color = new Color(0.2f, 0.5f, 0.95f);
            playerGo.AddComponent<CharacterController>();
            PlayerController player = playerGo.AddComponent<PlayerController>();
            DungeonController.WorldSpawn = spawn;

            ThirdPersonCamera follow = cam.gameObject.GetComponent<ThirdPersonCamera>();
            if (follow == null) follow = cam.gameObject.AddComponent<ThirdPersonCamera>();
            follow.Target = playerGo.transform;
            follow.Reader = reader;

            GameObject hudGo = new GameObject("HUD");
            HudController hud = hudGo.AddComponent<HudController>();   // Awake registra a instância (Toast)
            hud.Player = player;
            hud.Reader = reader;

            player.Init(reader, cam.transform, state);
            RegionTracker tracker = playerGo.AddComponent<RegionTracker>();
            tracker.Player = player;
            tracker.Map = map;

            // Inimigos do mundo (compartilhados no online; respawn de 30 s; ~1 em 10 nasce demoníaco)
            SeededRandomSource layout = new SeededRandomSource(4242);
            foreach (SpawnGroup g in map.Spawns)
            {
                for (int i = 0; i < g.Count; i++)
                {
                    float a = layout.NextInt(3600) / 3600f * Mathf.PI * 2f;
                    float r = Mathf.Sqrt(layout.NextInt(1000) / 1000f) * g.Radius;
                    int level = g.MinLevel + layout.NextInt(g.MaxLevel - g.MinLevel + 1);
                    Vector3 p = new Vector3(g.CenterX + Mathf.Cos(a) * r, 0f, g.CenterZ + Mathf.Sin(a) * r);
                    EnemyController e = EnemyFactory.Create(g.EnemyKind, level, p, player, false, DemonicRules.RollDemonic(EnemyFactory.Rng));
                    e.RerollDemonic = true;
                }
            }

            // Bosses de campo
            BossController firstBoss = null;
            foreach (FieldBossDefinition fb in map.FieldBosses)
            {
                GameObject boss = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                boss.name = Loc.T(fb.Id);
                boss.transform.localScale = new Vector3(2.5f, 2.5f, 2.5f);
                boss.transform.position = new Vector3(fb.X, 2.5f, fb.Z);
                BossController bc = boss.AddComponent<BossController>();
                bc.RespawnSeconds = fb.RespawnSeconds;
                bc.Init(player, fb.Id, fb.Level, BossScaling.For(fb.Level), new Color(0.45f, 0.45f, 0.5f));
                if (firstBoss == null) firstBoss = bc;
            }
            hud.Boss = firstBoss;

            // Missões da primeira vila
            GameObject spawnerGo = new GameObject("MissionSpawner");
            spawnerGo.transform.position = new Vector3(map.MissionAreaX, 0f, map.MissionAreaZ);
            MissionSpawner spawner = spawnerGo.AddComponent<MissionSpawner>();
            spawner.Player = player;
            spawner.Radius = map.MissionAreaRadius;

            // Masmorras: 3 por vila, cada uma com mapa próprio
            for (int i = 0; i < map.Dungeons.Count; i++)
            {
                DungeonDefinition def = map.Dungeons[i];
                DungeonController dungeon = DungeonController.Build(def, i, player, reader, WorldBuilder.Center(map.Region(def.VillageId).Bounds));
                DungeonPortal portal = WorldBuilder.DungeonEntrance(def).gameObject.AddComponent<DungeonPortal>();
                portal.Dungeon = dungeon;
                portal.Player = player;
                portal.Reader = reader;
            }

            GameMenu.Create(player, reader, map);

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            gameObject.AddComponent<DevCheats>().Player = player;
#endif
        }

        /// <summary>
        /// Carrega o idioma: texto original (pt-BR) → inglês por cima → idioma escolhido por cima (o que faltar cai no anterior).
        /// Escolha: PlayerPrefs "nx.lang" ou o idioma do sistema. Linhas inválidas viram aviso no Console.
        /// </summary>
        static void LoadLanguage(string language)
        {
            string chosen = PlayerPrefs.GetString("nx.lang", "");
            if (Languages.Get(chosen) == null) chosen = Languages.Match(System.Globalization.CultureInfo.CurrentUICulture.Name);
            if (Languages.Get(chosen) == null) chosen = language;
            LocalizationTable table = Read(Languages.Source);
            if (chosen != Languages.Source) table = table.Overlay(Read(Languages.Fallback));
            if (chosen != Languages.Source && chosen != Languages.Fallback) table = table.Overlay(Read(chosen));
            Loc.Current = table;
        }

        static LocalizationTable Read(string code)
        {
            TextAsset ta = Resources.Load<TextAsset>("Localization/" + code);
            if (ta == null) { Debug.LogWarning("Nexoria: arquivo de idioma não encontrado: Resources/Localization/" + code + ".txt"); return new LocalizationTable(code); }
            List<string> errors = new List<string>();
            LocalizationTable t = LocalizationTable.Parse(code, ta.text, errors);
            for (int i = 0; i < errors.Count; i++) Debug.LogWarning("Nexoria (" + code + "): " + errors[i]);
            return t;
        }
    }
}
