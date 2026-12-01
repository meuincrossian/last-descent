using System;

namespace LastDescent.Boss
{
    /// <summary>
    /// The Guardian's virtual armor as a shield pool split into one slice per pylon.
    /// Incoming damage drains the slices first (evenly across active slices); only the leftover
    /// reaches the boss HP. Destroying a pylon removes its slice for good. Slices regenerate
    /// after a short delay without armor hits, so the pylons must die to keep the boss exposed.
    /// Pure C# so it can be unit-tested.
    /// </summary>
    public sealed class BossArmorPool
    {
        private const float Epsilon = 0.0001f;

        private readonly float[] _current;
        private readonly float[] _max;
        private readonly bool[] _active;
        private float _sinceHit;

        /// <summary>Create a pool with <paramref name="slotCount"/> slices (one per pylon), all inactive.</summary>
        public BossArmorPool(int slotCount)
        {
            if (slotCount <= 0) throw new ArgumentOutOfRangeException(nameof(slotCount));
            _current = new float[slotCount];
            _max = new float[slotCount];
            _active = new bool[slotCount];
        }

        /// <summary>Number of slices (pylons).</summary>
        public int SlotCount => _current.Length;
        /// <summary>Armor a single full slice holds right now.</summary>
        public float PerSlotMax { get; private set; }
        /// <summary>Slices whose pylon still stands.</summary>
        public int ActiveCount { get { int n = 0; foreach (bool a in _active) if (a) n++; return n; } }
        /// <summary>Armor left over all active slices.</summary>
        public float Current { get { float s = 0f; for (int i = 0; i < _current.Length; i++) if (_active[i]) s += _current[i]; return s; } }
        /// <summary>Armor all active slices could hold.</summary>
        public float Max { get { float s = 0f; for (int i = 0; i < _max.Length; i++) if (_active[i]) s += _max[i]; return s; } }
        /// <summary>Armor as if every pylon stood (used as the 100% reference for the HUD).</summary>
        public float ReferenceMax => PerSlotMax * SlotCount;
        /// <summary>Current / ReferenceMax, 0..1. Each destroyed pylon lowers the cap by 1/SlotCount.</summary>
        public float Fraction => ReferenceMax > Epsilon ? Current / ReferenceMax : 0f;

        /// <summary>Is slice <paramref name="slot"/> still active?</summary>
        public bool IsActive(int slot) => _active[slot];
        /// <summary>Armor left in slice <paramref name="slot"/>.</summary>
        public float SlotCurrent(int slot) => _active[slot] ? _current[slot] : 0f;

        /// <summary>Turn every slice on, full, with <paramref name="perSlotMax"/> armor each.</summary>
        public void Activate(float perSlotMax)
        {
            PerSlotMax = Math.Max(0f, perSlotMax);
            for (int i = 0; i < SlotCount; i++)
            {
                _active[i] = true;
                _max[i] = PerSlotMax;
                _current[i] = PerSlotMax;
            }
            _sinceHit = 0f;
        }

        /// <summary>Add <paramref name="extraPerSlot"/> armor to every active slice (the 30 s escalation).
        /// The new armor is granted immediately; <paramref name="refill"/> also tops the slice up.</summary>
        public void RaiseMax(float extraPerSlot, bool refill)
        {
            if (extraPerSlot < 0f) extraPerSlot = 0f;
            PerSlotMax += extraPerSlot;
            for (int i = 0; i < SlotCount; i++)
            {
                if (!_active[i]) continue;
                _max[i] += extraPerSlot;
                _current[i] = refill ? _max[i] : Math.Min(_max[i], _current[i] + extraPerSlot);
            }
        }

        /// <summary>Remove slice <paramref name="slot"/> (its pylon was destroyed). Returns false if it was already gone.</summary>
        public bool Remove(int slot)
        {
            if (slot < 0 || slot >= SlotCount || !_active[slot]) return false;
            _active[slot] = false;
            _current[slot] = 0f;
            return true;
        }

        /// <summary>Remove every slice (boss died).</summary>
        public void Clear()
        {
            for (int i = 0; i < SlotCount; i++) { _active[i] = false; _current[i] = 0f; }
        }

        /// <summary>Soak <paramref name="damage"/> with the armor, spread evenly over slices that still have armor.
        /// Returns the damage left for HP.</summary>
        public float Absorb(float damage)
        {
            if (damage <= 0f) return 0f;
            float remaining = damage;
            for (int pass = 0; pass < SlotCount && remaining > Epsilon; pass++)
            {
                int withArmor = 0;
                for (int i = 0; i < SlotCount; i++) if (_active[i] && _current[i] > Epsilon) withArmor++;
                if (withArmor == 0) break;

                float share = remaining / withArmor;
                for (int i = 0; i < SlotCount; i++)
                {
                    if (!_active[i] || _current[i] <= Epsilon) continue;
                    float take = Math.Min(share, _current[i]);
                    _current[i] -= take;
                    remaining -= take;
                }
            }
            if (remaining < damage) _sinceHit = 0f;
            return remaining <= Epsilon ? 0f : remaining;
        }

        /// <summary>Advance time. After <paramref name="delay"/> seconds without armor hits, every active slice regains
        /// <paramref name="perSlotPerSecond"/> armor per second. Returns true if any armor was regained.</summary>
        public bool Tick(float dt, float perSlotPerSecond, float delay)
        {
            _sinceHit += dt;
            if (_sinceHit < delay || perSlotPerSecond <= 0f) return false;
            bool changed = false;
            for (int i = 0; i < SlotCount; i++)
            {
                if (!_active[i] || _current[i] >= _max[i]) continue;
                _current[i] = Math.Min(_max[i], _current[i] + perSlotPerSecond * dt);
                changed = true;
            }
            return changed;
        }
    }
}
