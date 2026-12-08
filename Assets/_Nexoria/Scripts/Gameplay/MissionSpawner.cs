using System.Collections.Generic;
using Nexoria.Core;
using UnityEngine;

namespace Nexoria.Gameplay
{
    /// <summary>
    /// Gera os inimigos da missão ativa do jogador numa área própria, mantendo 3 a 5 vivos por ciclo
    /// até completar o objetivo (regras em MissionTracker, Core). Missões são individuais.
    /// </summary>
    public sealed class MissionSpawner : MonoBehaviour
    {
        public PlayerController Player;
        public float Radius = 7f;
        public float SecondsBetweenCycles = 1.5f;

        readonly List<EnemyController> _alive = new List<EnemyController>();
        int _runId = -1;
        bool _hadMission;
        float _cooldown;

        void Update()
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

            _cooldown -= Time.deltaTime;
            if (_cooldown > 0f) return;

            int need = t.SpawnsNeeded();
            if (need <= 0) return;
            for (int i = 0; i < need; i++)
            {
                float angle = Random.Range(0f, Mathf.PI * 2f);
                float dist = Random.Range(1.5f, Radius);
                Vector3 pos = transform.position + new Vector3(Mathf.Cos(angle) * dist, 0f, Mathf.Sin(angle) * dist);
                EnemyController e = EnemyFactory.Create(t.Active.EnemyKind, t.Active.EnemyLevel, pos, Player, true, false);
                e.Died += OnDied;
                _alive.Add(e);
            }
            t.OnSpawned(need);
            _cooldown = SecondsBetweenCycles;
        }

        void OnDied(EnemyController e) { _alive.Remove(e); }

        void DespawnAll()
        {
            for (int i = 0; i < _alive.Count; i++)
                if (_alive[i] != null) Destroy(_alive[i].gameObject);
            _alive.Clear();
        }
    }
}
