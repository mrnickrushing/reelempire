using System;

namespace ReelEmpire.Core
{
    /// <summary>
    /// A phone clock that ran ahead and was put right. Times saved under the wrong date would stand still until the calendar
    /// caught up with it: no gift, no chest, no orders and no season for as long as it had been ahead. What was left of a
    /// timer is capped at its own full length at once. Day stamps wait until the clock has stayed back for most of a day, so
    /// setting it back and forward again still reopens nothing.
    /// Any new saved real time or day number must be added here.
    /// </summary>
    public sealed partial class Sim
    {
        const double StaysBack = 20 * 3600;

        void RepairClock()
        {
            double now = RealNow(); var st = State;
            double Cap(double at, double most) { return at > now + most ? now + most : at; }
            st.chestAt = Cap(st.chestAt, ChestEvery); st.orderAt = Cap(st.orderAt, OrderGap); st.contractAt = Cap(st.contractAt, ContractEvery);
            st.boostUntil = Cap(st.boostUntil, BoostCap);
            if (st.contract != null) { st.contract.until = Cap(st.contract.until, 3600); st.contract.shoalAt = Cap(st.contract.shoalAt, 3600); }
            if (st.charter != null) st.charter.until = Cap(st.charter.until, CharterLength);
            foreach (var v in st.voyages) v.doneAt = Cap(v.doneAt, Voyages[Math.Max(0, Math.Min(Voyages.Length - 1, v.kind))].Seconds);
            foreach (var c in st.crew) { c.skillReady = Cap(c.skillReady, 2 * 3600); c.skillUntil = Cap(c.skillUntil, 600); }
            foreach (var h in st.harbours) h.focusAt = Cap(h.focusAt, 0);
            foreach (var p in st.pending) if (p.since > now) p.since = now;

            long today = Today, season = SeasonAt(now + 86400);
            bool ahead = st.giftDay > today + 1 || st.taskDay > today + 1 || st.adDay > today + 1 || st.warpDay > today + 1 || st.fishDay > today + 1 || st.doubleDay > today + 1
                || st.firstDay > today + 1 || st.xmasSeenDay > today + 1 || st.derbyPrizeFor > DerbyIndex + 1 || st.derbyIndex > DerbyIndex + 1 || st.seasonIndex > season;
            if (!ahead) { st.clockBackAt = 0; return; }
            if (st.clockBackAt <= 0 || st.clockBackAt > now) { st.clockBackAt = now; return; }
            if (now - st.clockBackAt < StaysBack) return;
            st.clockBackAt = 0;
            st.giftDay = Math.Min(st.giftDay, today - 1); st.taskDay = Math.Min(st.taskDay, today - 1); st.adDay = Math.Min(st.adDay, today - 1); st.warpDay = Math.Min(st.warpDay, today - 1);
            st.fishDay = Math.Min(st.fishDay, today - 1); st.doubleDay = Math.Min(st.doubleDay, today - 1); st.xmasSeenDay = Math.Min(st.xmasSeenDay, today - 1);
            st.firstDay = Math.Min(st.firstDay, today);
            if (st.derbyIndex > DerbyIndex) { st.derbyScore = 0; st.derbyGoals = 0; st.derbyKinds.Clear(); }      // fished under another weekend's rules
            st.derbyPrizeFor = Math.Min(st.derbyPrizeFor, DerbyIndex - 1); st.derbyIndex = Math.Min(st.derbyIndex, DerbyIndex); st.derbyLastIndex = Math.Min(st.derbyLastIndex, DerbyIndex - 1);
            if (st.seasonIndex > season)
            {
                long real = SeasonAt(now);
                if (st.lastSeasonIndex == real)
                {
                    // The season really running had been closed by the wrong date: its points, claims and paid pass come back.
                    bool pass = st.lastSeasonPremium || st.seasonPremiumIndex == st.seasonIndex;
                    st.seasonPoints = Math.Max(st.lastSeasonPoints, st.seasonPoints);
                    st.seasonFree = st.lastSeasonFree; st.seasonPaid = st.lastSeasonPaid;
                    st.seasonPremiumIndex = pass ? real : -1;
                    st.lastSeasonIndex = -1; st.lastSeasonPoints = 0; st.lastSeasonFree = st.lastSeasonPaid = 0; st.lastSeasonPremium = false;
                }
                else if (st.seasonPremiumIndex == st.seasonIndex) st.seasonPremiumIndex = real;
                st.seasonIndex = real;
            }
        }

        /// <summary>Gems paid for something finished and never collected before its day was over (the HUD says so once).</summary>
        public int TakeSettled() { int n = State.settledGems; State.settledGems = 0; return n; }

        void Settle(int gems) { State.gems += gems; State.settledGems += gems; }
    }
}
