using System.Collections.Generic;
using Godot;
using Nexoria.Core;

namespace Nexoria.GodotApp.Game
{
    /// <summary>
    /// Gera os inimigos da missão ativa numa área própria, mantendo 3 a 5 vivos por ciclo até completar o objetivo
    /// (regras em MissionTracker, Core). Missões são individuais.
    /// </summary>
    public partial class MissionSpawner : Node3D
    {
        public PlayerBody Player;
        public float AreaRadius = 7f;
        public float SecondsBetweenCycles = 1.5f;

        readonly List<EnemyBody> _alive = new List<EnemyBody>();
        readonly RandomNumberGenerator _rng = new RandomNumberGenerator();
        int _runId = -1;
        bool _hadMission;
        float _cooldown;

        public override void _Process(double delta)
        {
            if (Player == null || Player.State == null) return;
            MissionTracker t = Player.State.Missions;

            bool hasMission = t.Active != null;
            if (!hasMission || t.RunId != _runId)
            {
                if (_hadMission) DespawnAll();   // concluída, abandonada ou trocada
                _runId = t.RunId;
                _hadMission = hasMission;
                _cooldown = 0f;
            }
            if (!hasMission) return;

            _cooldown -= (float)delta;
            if (_cooldown > 0f) return;

            int need = t.SpawnsNeeded();
            if (need <= 0) return;
            for (int i = 0; i < need; i++)
            {
                float angle = _rng.RandfRange(0f, Mathf.Pi * 2f), dist = _rng.RandfRange(1.5f, AreaRadius);
                Vector3 pos = GlobalPosition + new Vector3(Mathf.Cos(angle) * dist, 0f, Mathf.Sin(angle) * dist);
                EnemyBody e = EnemyFactory.Create(GetParent(), t.Active.EnemyKind, t.Active.EnemyLevel, pos, Player, true, false);
                e.Died += OnDied;
                _alive.Add(e);
            }
            t.OnSpawned(need);
            _cooldown = SecondsBetweenCycles;
        }

        void OnDied(EnemyBody e) { _alive.Remove(e); }

        void DespawnAll()
        {
            foreach (EnemyBody e in _alive) if (IsInstanceValid(e)) e.QueueFree();
            _alive.Clear();
        }
    }
}
