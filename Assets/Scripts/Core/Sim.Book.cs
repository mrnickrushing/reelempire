using System;
using System.Collections.Generic;

namespace ReelEmpire.Core
{
    /// <summary>The species book: what bites, and what has been caught.</summary>
    public sealed partial class Sim
    {
        SpeciesDef PickSpecies(HarbourState h, BaitDef bait)
        {
            var festive = FestiveBite(false); if (festive != null) return festive;
            var odds = OddsFor(h, bait);
            int roll = (int)(Roll() * 1000), r = 0, acc = 0;
            for (; r < odds.Length - 1; r++) { acc += odds[r]; if (roll < acc) break; }
            if (r < (int)Rarity.Rare && SkillRunning("rare")) r = (int)Rarity.Rare;      // the Old Grounds: nothing common comes up
            var all = Book.In(h.id);
            // The rolled rarity, or the nearest commoner one that is biting now.
            for (int want = r; want >= 0; want--)
            {
                var pool = all.FindAll(s => (int)s.Rarity == want && (bait.AnyTime || Biting(s)));
                if (pool.Count > 0) return pool[(int)(Roll() * pool.Count)];
            }
            return all[0];
        }

        /// <summary>Whether a species bites in the present conditions.</summary>
        public bool Biting(SpeciesDef s) { return Holds(s.When); }


        public SpeciesEntry Entry(string id) { return State.species.Find(e => e.id == id); }
        public int CaughtIn(string harbour) { int n = 0; foreach (var e in State.species) if (e.id.StartsWith(harbour + ".", StringComparison.Ordinal)) n++; return n; }
        public int SpeciesCaught { get { return State.species.Count; } }
        /// <summary>The kinds in the six waters (96): the book's whole, the festive fish being a page of their own.</summary>
        public static int RegularSpecies { get { return Book.Species.FindAll(sp => !IsFestive(sp)).Count; } }
        public int RegularCaught { get { int n = 0; foreach (var e in State.species) { var sp = Book.Get(e.id); if (sp != null && !IsFestive(sp)) n++; } return n; } }
        /// <summary>The heaviest fish in the book, kilos.</summary>
        public float HeaviestKg { get { float m = 0; foreach (var e in State.species) if (e.best > m) m = e.best; return m; } }

        /// <summary>Notes a catch. True the first time the species is caught (which pays gems).</summary>
        bool _lastRecord;
        bool Record(SpeciesDef sp, float kg)
        {
            var e = Entry(sp.Id);
            bool first = e == null;
            if (first) { e = new SpeciesEntry { id = sp.Id }; State.species.Add(e); State.gems += Content.RarityGems[(int)sp.Rarity]; State.notes++; }
            e.count++;
            _lastRecord = !first && kg > e.best;      // a personal best on a kind already in the book (the Variety Derby counts it)
            if (kg > e.best) e.best = kg;
            return first;
        }
    }
}
