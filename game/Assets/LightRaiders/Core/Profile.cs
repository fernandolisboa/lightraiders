using System;
using System.Collections.Generic;
using System.Linq;

namespace LightRaiders.Core
{
    /// <summary>Why a raid did not start.</summary>
    public enum RaidRefusal
    {
        None,
        /// <summary>The last raid has no result yet.</summary>
        AlreadyInRaid,
        StashOverCapacity,
        /// <summary>The server hands out the free kit after the raid starts; a loadout cannot claim it.</summary>
        FreeItemInLoadout,
        NotInStash,
        /// <summary>The server does not know yet who this is.</summary>
        NotInFold,
        /// <summary>The raid in which this player fell goes on.</summary>
        Fallen,
        /// <summary>It breaks a rule of the slots.</summary>
        ForbiddenLoadout,
        /// <summary>A raid that is not on record would cost the loadout if the server crashed.</summary>
        NotSaved
    }

    /// <summary>What the server remembers about one player between raids, and through a crash in the middle of one.</summary>
    public sealed class Profile
    {
        private ItemStack[] _brought;

        public Profile()
            : this(new Stash(), new LumenBalance(), 0, null)
        {
        }

        internal Profile(Stash stash, LumenBalance lumens, int raidsStarted, ItemStack[] brought)
        {
            if (raidsStarted < 0)
                throw new ArgumentOutOfRangeException(nameof(raidsStarted), raidsStarted, null);

            Stash = stash;
            Lumens = lumens;
            RaidsStarted = raidsStarted;
            _brought = brought;
        }

        /// <summary>
        /// A stand-in made of what a client was told, to ask the stations what they would do. What happens to it changes
        /// nothing anywhere.
        /// </summary>
        public static Profile StandIn(IEnumerable<ItemStack> stash, long lumens)
        {
            var standIn = new Profile(new Stash(), new LumenBalance(lumens), 0, null);
            foreach (ItemStack stack in stash)
                standIn.Stash.Add(stack);
            return standIn;
        }

        public Stash Stash { get; }

        public LumenBalance Lumens { get; }

        /// <summary>Also the id of the latest raid, so an id never repeats within a profile.</summary>
        public int RaidsStarted { get; private set; }

        public bool IsInRaid => _brought != null;

        /// <summary>What left the Stash for the raid in progress; empty outside a raid.</summary>
        public IReadOnlyList<ItemStack> Brought => Array.AsReadOnly(_brought ?? Array.Empty<ItemStack>());

        /// <summary>
        /// Moves the loadout out of the Stash and opens the raid's record, or changes nothing. Save the profile before
        /// the Raider spawns. Joining a raid in progress gets an id of its own.
        /// </summary>
        public RaidRefusal StartRaid(Inventory loadout, out int raidId)
        {
            raidId = 0;
            if (IsInRaid)
                return RaidRefusal.AlreadyInRaid;
            if (Stash.IsOverCapacity)
                return RaidRefusal.StashOverCapacity;

            ItemStack[] brought = loadout.Slots.Where(stack => !stack.IsEmpty).ToArray();
            if (brought.Any(stack => stack.IsFree))
                return RaidRefusal.FreeItemInLoadout;
            if (!Stash.TryTake(brought))
                return RaidRefusal.NotInStash;

            _brought = brought;
            raidId = ++RaidsStarted;
            return RaidRefusal.None;
        }

        /// <summary>
        /// Brings home what the result keeps and closes the record. Returns false, changing nothing, for a raid that is
        /// not the one in progress, such as a result that arrives twice.
        /// </summary>
        public bool FinishRaid(RaidResult result)
        {
            if (!IsInRaid || result.RaidId != RaidsStarted)
                return false;

            foreach (ItemStack stack in result.ReturnsBrought ? _brought : result.Kept)
                Stash.Add(stack);
            _brought = null;
            return true;
        }
    }
}
