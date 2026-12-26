using System.Linq;
using Nevergreen.Data;

namespace Nevergreen.Combat
{
    /// <summary>
    /// Non-stackable Riposte status instance.
    /// Re-applying Riposte replaces any existing Riposte instance on the host,
    /// resetting duration, amplitude, and source to the newest application.
    /// </summary>
    public class RiposteStatusInstance : StatusEffectInstance
    {
        public RiposteStatusInstance(int amplitude, int duration)
            : base(StatusType.Riposte, amplitude, duration)
        {
        }

        public override void OnAdded(CombatCharacter host)
        {
            base.OnAdded(host);

            if (host == null) return;

            // Riposte does not stack: newest application replaces any existing Riposte on this host
            var existingRipostes = host.statusEffects
                .Where(s => s != this && s.type == StatusType.Riposte)
                .ToList();
            foreach (var oldRiposte in existingRipostes)
            {
                host.RemoveStatus(oldRiposte);
            }
        }
    }
}

