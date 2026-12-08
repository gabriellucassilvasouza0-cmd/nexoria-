using Nexoria.Core;
using UnityEngine;

namespace Nexoria.Gameplay
{
    public interface IDamageable
    {
        bool IsAlive { get; }
        /// <param name="rawDamage">ataque do atacante × multiplicador (a mitigação é feita por quem recebe)</param>
        HitResult ReceiveHit(float rawDamage, Vector3 attackerPosition);
    }
}
