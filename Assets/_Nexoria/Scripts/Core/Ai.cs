namespace Nexoria.Core
{
    public enum AiAction { Idle = 0, Chase = 1, Windup = 2, Strike = 3, Recover = 4 }

    /// <summary>IA corpo a corpo simples e testável: perseguir, preparar golpe (telegrafar), golpear, recuperar.</summary>
    public sealed class MeleeBrain
    {
        private enum State { Idle, Chase, Windup, Recover }

        public float AggroRange = 12f;
        public float AttackRange = 2f;
        public float WindupTime = 0.6f;
        public float RecoverTime = 0.9f;

        private State _state = State.Idle;
        private float _timer;

        public void Reset() { _state = State.Idle; _timer = 0f; }

        public AiAction Update(float dt, float distance, bool targetAlive)
        {
            if (!targetAlive) { _state = State.Idle; return AiAction.Idle; }
            switch (_state)
            {
                case State.Idle:
                    if (distance > AggroRange) return AiAction.Idle;
                    _state = State.Chase;
                    goto case State.Chase;
                case State.Chase:
                    if (distance > AggroRange * 1.5f) { _state = State.Idle; return AiAction.Idle; }
                    if (distance <= AttackRange)
                    {
                        _state = State.Windup;
                        _timer = WindupTime;
                        return AiAction.Windup;
                    }
                    return AiAction.Chase;
                case State.Windup:
                    _timer -= dt;
                    if (_timer <= 0f)
                    {
                        _state = State.Recover;
                        _timer = RecoverTime;
                        return AiAction.Strike;
                    }
                    return AiAction.Windup;
                case State.Recover:
                    _timer -= dt;
                    if (_timer <= 0f) _state = State.Chase;
                    return AiAction.Recover;
            }
            return AiAction.Idle;
        }
    }

    public enum BossAction
    {
        Idle = 0, Chase = 1,
        TelegraphSlash = 2, TelegraphSlam = 3,
        StrikeSlash = 4, StrikeSlam = 5,
        Recover = 6
    }

    /// <summary>Boss com padrão: Golpe (curto alcance) alternando com Pancada em área (longa preparação).</summary>
    public sealed class BossBrain
    {
        private enum State { Idle, Chase, Windup, Recover }

        public float AggroRange = 40f;
        public float SlashRange = 3.5f;
        public float SlamRadius = 6f;
        public float SlashWindup = 0.6f;
        public float SlamWindup = 1.2f;
        public float RecoverTime = 1.0f;
        public float SlashMultiplier = 1.0f;
        public float SlamMultiplier = 1.6f;
        public float WindupScale = 1.0f;     // < 1 = mais rápido (Fúria)

        private State _state = State.Idle;
        private float _timer;
        private bool _nextSlam;
        private bool _currentSlam;

        public bool CurrentIsSlam { get { return _currentSlam; } }
        public float CurrentMultiplier { get { return _currentSlam ? SlamMultiplier : SlashMultiplier; } }
        public float CurrentStrikeRadius { get { return _currentSlam ? SlamRadius : SlashRange + 0.8f; } }

        public void Reset()
        {
            _state = State.Idle; _timer = 0f; _nextSlam = false; _currentSlam = false; WindupScale = 1f;
        }

        public BossAction Update(float dt, float distance, bool targetAlive)
        {
            if (!targetAlive) { _state = State.Idle; return BossAction.Idle; }
            switch (_state)
            {
                case State.Idle:
                    if (distance > AggroRange) return BossAction.Idle;
                    _state = State.Chase;
                    goto case State.Chase;
                case State.Chase:
                    float needed = _nextSlam ? SlamRadius : SlashRange;
                    if (distance <= needed)
                    {
                        _currentSlam = _nextSlam;
                        _state = State.Windup;
                        _timer = (_currentSlam ? SlamWindup : SlashWindup) * WindupScale;
                        return _currentSlam ? BossAction.TelegraphSlam : BossAction.TelegraphSlash;
                    }
                    return BossAction.Chase;
                case State.Windup:
                    _timer -= dt;
                    if (_timer <= 0f)
                    {
                        _state = State.Recover;
                        _timer = RecoverTime * WindupScale;
                        _nextSlam = !_currentSlam;
                        return _currentSlam ? BossAction.StrikeSlam : BossAction.StrikeSlash;
                    }
                    return _currentSlam ? BossAction.TelegraphSlam : BossAction.TelegraphSlash;
                case State.Recover:
                    _timer -= dt;
                    if (_timer <= 0f) _state = State.Chase;
                    return BossAction.Recover;
            }
            return BossAction.Idle;
        }
    }
}
