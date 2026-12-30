using System.Collections.Generic;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using LightRaiders.Core;
using UnityEngine;

namespace LightRaiders
{
    /// <summary>
    /// What the ranks that hunt share on the server: each tick, once the unit has manifested, it perceives the
    /// Raiders, lets its core state machine decide and carries the answer out (ADR-0005, ADR-0009). Clients see the
    /// replicated transform, and draw its tell from the replicated state and the tick it began.
    /// </summary>
    [RequireComponent(typeof(ChoirUnit))]
    public abstract class ChoirHunter : NetworkBehaviour
    {
        private readonly SyncVar<uint> _stateStartTick = new();
        private readonly List<PerceivedRaider> _raiders = new List<PerceivedRaider>();

        public uint StateStartTick => _stateStartTick.Value;

        protected ChoirUnit Unit { get; private set; }
        protected NavMeshWalker Walker { get; private set; }

        public override void OnStartServer()
        {
            Unit = GetComponent<ChoirUnit>();
            Walker = CreateWalker((float)base.TimeManager.TickDelta);
            Begin(base.TimeManager.TickRate, Unit.Group);
            base.TimeManager.OnTick += ServerTick;
        }

        public override void OnStopServer()
        {
            End();
            if (base.TimeManager != null)
                base.TimeManager.OnTick -= ServerTick;
        }

        protected abstract NavMeshWalker CreateWalker(float tickSeconds);

        /// <summary>Makes a new state machine and publishes its state: pooled instances are reused.</summary>
        protected abstract void Begin(int ticksPerSecond, ChoirGroup group);

        /// <summary>The unit is gone: its group stops counting it.</summary>
        protected abstract void End();

        protected abstract void Act(uint tick, IReadOnlyList<PerceivedRaider> raiders);

        protected void PublishStateStart(uint tick) => _stateStartTick.Value = tick;

        private void ServerTick()
        {
            // A bolt or a blow can despawn this unit earlier in the same tick.
            if (!IsServerInitialized || Unit.IsManifesting)
                return;

            ChoirSenses.PerceiveRaiders(Unit, _raiders);
            Act(base.TimeManager.Tick, _raiders);
        }
    }
}
