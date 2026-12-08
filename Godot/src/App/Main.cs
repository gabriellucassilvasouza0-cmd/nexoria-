using System;
using System.Collections.Generic;
using Godot;
using Nexoria.Core;
using Nexoria.GodotApp.Game;
using Nexoria.GodotApp.Ui;
using Nexoria.GodotApp.Visual;
using Nexoria.GodotApp.World;

namespace Nexoria.GodotApp.App
{
    /// <summary>
    /// Monta o jogo em tempo de execução (porte do ArenaBootstrap da Unity): idioma, céu e luz, mundo contínuo
    /// (Reino Humano + Elficardia), jogador (PlayerState do Core), inimigos com demoníacos, Boss de campo, missões,
    /// 6 masmorras, HUD e menus. Modo offline com save local; o online (servidor autoritativo) é a próxima etapa.
    /// </summary>
    public partial class Main : Node3D
    {
        public static Main Instance;
        LocalSave _save;
        bool _wiping;

        static int CountVisible(Node n)
        {
            int c = 0; var v = n as MeshInstance3D; if (v != null && v.IsVisibleInTree()) c++;
            foreach (Node ch in n.GetChildren()) c += CountVisible(ch);
            return c;
        }

        public override void _Ready()
        {
            Instance = this;
            if (ModelShowcase.Active) { AddChild(new ModelShowcase()); return; }
            DisplayServer.ScreenSetOrientation(DisplayServer.ScreenOrientation.Sensor);   // celular: gira em pé/deitado
            GameText.Load();

            WorldMap map = WorldMap.CreateDefault();
            foreach (string problem in map.Validate()) GD.PushError("Nexoria (mapa): " + problem);

            // céu, névoa, pós-processamento e sol (visual anime)
            DirectionalLight3D sun;
            Atmosphere.Build(this, out sun);

            FollowCamera cam = new FollowCamera { Name = "Câmera", Far = 400f };
            AddChild(cam);
            cam.MakeCurrent();
            GraphicsQuality.Bind(GetViewport(), sun, cam);
            GraphicsQuality.LoadAndApply();
            { string g = System.Environment.GetEnvironmentVariable("NX_GFX"); int gi; if (!string.IsNullOrEmpty(g) && int.TryParse(g, out gi) && gi >= 0 && gi <= 2) GraphicsQuality.Apply((Nexoria.Core.GraphicsTier)gi, false); }   // teste: força o nível   // Baixo/Médio/Alto salvo (celular começa no Baixo, 30 fps)

            WorldBuilder.Build(this, map);

            InputState reader = new InputState { Name = "Entrada" };
            AddChild(reader);

            // Jogador: continua o personagem salvo neste aparelho; senão nasce um novo (raça sorteada)
            RaceCatalog races = RaceCatalog.CreateDefault();
            ItemCatalog items = ItemCatalog.CreateDefault(races);
            SeededRandomSource rng0 = new SeededRandomSource(System.Environment.TickCount);
            PlayerState state = LocalSave.TryLoad(races, items, rng0) ?? PlayerState.CreateNew(races, items, rng0);
            _save = new LocalSave { Name = "Save" };
            AddChild(_save);
            _save.Bind(state);

            Vector3 spawn = new Vector3(map.SpawnX, 0.1f, map.SpawnZ);
            PlayerBody player = new PlayerBody();
            AddChild(player);
            player.Init(reader, cam, state, spawn);
            player.AutoAim = Settings.GetString("aim", "auto") != "manual";
            Dungeon.WorldSpawn = spawn;
            cam.Target = player;
            cam.Reader = reader;

            Hud hud = new Hud { Name = "HUD" };
            AddChild(hud);
            hud.Player = player;
            hud.Reader = reader;

            AddChild(new RegionTracker { Name = "Regiões", Player = player, Map = map });

            // Inimigos do mundo (respawn de 30 s; ~1 em 10 nasce demoníaco). Mesmo layout da Unity (semente 4242).
            AddChild(new CreatureLod { Name = "LOD", Player = player });
            Node3D enemies = new Node3D { Name = "Inimigos" };
            AddChild(enemies);
            SeededRandomSource layout = new SeededRandomSource(4242);
            foreach (SpawnGroup g in map.Spawns)
            {
                for (int i = 0; i < g.Count; i++)
                {
                    float a = layout.NextInt(3600) / 3600f * Mathf.Pi * 2f;
                    float r = Mathf.Sqrt(layout.NextInt(1000) / 1000f) * g.Radius;
                    int level = g.MinLevel + layout.NextInt(g.MaxLevel - g.MinLevel + 1);
                    Vector3 p = new Vector3(g.CenterX + Mathf.Cos(a) * r, 0f, g.CenterZ + Mathf.Sin(a) * r);
                    EnemyBody en = EnemyFactory.Create(enemies, g.EnemyKind, level, p, player, false, DemonicRules.RollDemonic(EnemyFactory.Rng));
                    en.RerollDemonic = true;
                }
            }

            // Bosses de campo
            MapView.FieldBosses.Clear();
            foreach (FieldBossDefinition fb in map.FieldBosses)
            {
                BossBody boss = new BossBody { Name = fb.Id, Position = new Vector3(fb.X, 0f, fb.Z), RespawnSeconds = fb.RespawnSeconds };
                AddChild(boss);
                boss.Init(player, fb.Id, fb.Level, BossScaling.For(fb.Level), new Color(0.45f, 0.45f, 0.5f), 2.5f);
                MapView.FieldBosses.Add(boss);
                if (hud.FieldBoss == null) hud.FieldBoss = boss;
            }

            AddChild(new MissionSpawner { Name = "Missões", Position = new Vector3(map.MissionAreaX, 0f, map.MissionAreaZ), Player = player, AreaRadius = map.MissionAreaRadius });

            // Masmorras: 3 por vila, cada uma com mapa próprio
            for (int i = 0; i < map.Dungeons.Count; i++)
            {
                DungeonDefinition def = map.Dungeons[i];
                Dungeon dungeon = Dungeon.Build(this, def, i, player, reader, WorldBuilder.Center(map.Region(def.VillageId).Bounds));
                Node3D arch = WorldBuilder.DungeonEntrance(this, def);
                arch.AddChild(new DungeonPortal { Target = dungeon, Player = player, Reader = reader });
            }

            GameMenu menu = new GameMenu { Name = "Menu" };
            AddChild(menu);
            menu.Init(player, reader, map);
            BuildNpcs(map, player, reader, menu);
                        if (System.Environment.GetEnvironmentVariable("NX_PERF") == "1")
            {
                var t = new Timer { WaitTime = 2.0, Autostart = true };
                t.Timeout += () => GD.Print("PERF nodes=" + Performance.GetMonitor(Performance.Monitor.ObjectNodeCount)
                    + " objs=" + Performance.GetMonitor(Performance.Monitor.RenderTotalObjectsInFrame)
                    + " draws=" + Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame)
                    + " prims=" + Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame)
                    + " fps=" + Performance.GetMonitor(Performance.Monitor.TimeFps));
                AddChild(t);
                var dump = new Timer { WaitTime = 3.0, Autostart = true, OneShot = true };
                dump.Timeout += () =>
                {
                    var cnt = new System.Collections.Generic.Dictionary<string, int[]>();
                    foreach (Node n in GetTree().Root.FindChildren("*", "MeshInstance3D", true, false))
                    {
                        Node a = n; while (a.GetParent() != null && a.GetParent() != this && a.GetParent() != GetTree().Root) a = a.GetParent();
                        string k = a.Name;
                        int[] c; if (!cnt.TryGetValue(k, out c)) { c = new int[2]; cnt[k] = c; }
                        c[0]++; var mi = (MeshInstance3D)n; if (mi.Mesh != null) c[1] += mi.Mesh.GetSurfaceCount();
                    }
                    foreach (var kv in cnt) if (kv.Value[0] > 20) GD.Print("MESHES " + kv.Key + " inst=" + kv.Value[0] + " surf=" + kv.Value[1]);
                };
                var en2 = new Timer { WaitTime = 4.0, Autostart = true, OneShot = true };
                en2.Timeout += () =>
                {
                    int vis = 0, tot = 0; var byKind = new System.Collections.Generic.Dictionary<string,int>();
                    foreach (Node n in GetTree().Root.FindChildren("*", "Node3D", true, false))
                    {
                        EnemyBody e = n as EnemyBody; if (e == null) continue; tot++;
                        if (e.Visible) { vis++; int c; byKind.TryGetValue(e.Kind, out c); byKind[e.Kind] = c + 1; }
                    }
                    GD.Print("VISIBLEMESH=" + CountVisible(GetTree().Root)); GD.Print("ENEMIES total=" + tot + " visible=" + vis);
                    foreach (var kv in byKind) GD.Print("  kind " + kv.Key + " " + kv.Value);
                };
                AddChild(en2);
                AddChild(dump);
            }
            string nxTp = System.Environment.GetEnvironmentVariable("NX_TP");   // teste: "x,z" teleporta o jogador
            if (!string.IsNullOrEmpty(nxTp)) { string[] xz = nxTp.Split(','); player.Teleport(new Vector3(float.Parse(xz[0], System.Globalization.CultureInfo.InvariantCulture), 0.5f, float.Parse(xz[1], System.Globalization.CultureInfo.InvariantCulture))); }
            string nxMenu = System.Environment.GetEnvironmentVariable("NX_MENU");
            if (nxMenu != null) menu.DebugOpen(int.Parse(nxMenu));

            if (OS.IsDebugBuild()) AddChild(new DevCheats { Name = "Teste", Player = player });   // nunca na exportação final
        }

        /// <summary>NPCs das vilas: missões e mestre de estilos em cada reino (a loja de teste da web não existe no Godot ainda).</summary>
        void BuildNpcs(WorldMap map, PlayerBody player, InputState reader, GameMenu menu)
        {
            Node3D root = new Node3D { Name = "NPCs" };
            AddChild(root);
            Vector3 val = WorldBuilder.Center(map.Region("village_valtena").Bounds), lun = WorldBuilder.Center(map.Region("village_lunaris").Bounds);
            Look humanMis = new Look { Female = true, Skin = "#e8b48f", Shirt = "#9a3a2a", Pants = "#3a2a20", Skirt = "#7a2a20", Hair = "pony", HairColor = "#6a3a1a", Eyes = "#3a5a8a", Trim = "#d8b45a" };
            Look elfMis = new Look { Female = true, Skin = "#f6dcc2", Shirt = "#2f7f78", Pants = "#204a40", Skirt = "#245f5a", Hair = "long", HairColor = "#e9e0b0", Eyes = "#2f8f5f", Trim = "#d8b45a" };
            Look humanMaster = new Look { Skin = "#d9a27c", Shirt = "#f2efe6", Pants = "#2a2a2a", Hair = "short", HairColor = "#1a1a1a", Eyes = "#3a2a1a", Trim = "#c0392b" };
            Look elfMaster = new Look { Skin = "#f6dcc2", Shirt = "#2f5f78", Pants = "#1a2a3a", Hair = "long", HairColor = "#dfe8f0", Eyes = "#2f8f8f", Trim = "#7affd6" };
            AddNpc(root, player, reader, menu, val, 5f, Mathf.Pi * 0.75f, humanMis, "npc.missions_human", GameMenu.Tab.Missions, true);
            AddNpc(root, player, reader, menu, val, 5f, Mathf.Pi * 0.25f, humanMaster, "npc.styles_human", GameMenu.Tab.Styles, false);
            AddNpc(root, player, reader, menu, lun, 5f, Mathf.Pi * 0.75f, elfMis, "npc.missions_elf", GameMenu.Tab.Missions, true);
            AddNpc(root, player, reader, menu, lun, 5f, Mathf.Pi * 0.25f, elfMaster, "npc.styles_elf", GameMenu.Tab.Styles, false);
        }

        static void AddNpc(Node3D root, PlayerBody player, InputState reader, GameMenu menu, Vector3 village, float radius, float angle, Look look, string nameKey, GameMenu.Tab tab, bool marker)
        {
            Npc n = new Npc { Name = nameKey, Position = village + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius),
                Player = player, Reader = reader, Menu = menu, Tab = tab, NameKey = nameKey, Marker = marker };
            root.AddChild(n);
            n.Build(look, WorldBuilder.YawTo(new Vector3(-Mathf.Cos(angle), 0f, -Mathf.Sin(angle))));
        }

        /// <summary>Apaga o save deste aparelho e recomeça (nasce um personagem novo, raça sorteada de novo).</summary>
        public void WipeAndRestart()
        {
            if (_wiping) return;
            _wiping = true;
            _save.Bind(null);   // não salva de novo ao sair
            LocalSave.Delete();
            Dungeon.Current = null;
            GetTree().ReloadCurrentScene();
        }
    }
}
