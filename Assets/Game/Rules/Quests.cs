using System;

namespace Game.Rules
{
    public enum QuestId { SlimeHunt, WolfPelts, Guardian }
    /// <summary>Ready: the goal is met, waiting to be handed in. Done: handed in.</summary>
    public enum QuestState { Locked, Available, Active, Ready, Done }

    /// <summary>
    /// Yaşar's three quests, one after another, one at a time. Lives in Session.
    /// Pelt and guardian progress are read live (Session.Inventory, Session.BossDefeated), so they can never drift:
    /// selling a pelt drops the quest back to Active, a boss killed before accepting makes it Ready at once.
    /// </summary>
    public sealed class Quests
    {
        // The only place quest names and numbers live (spec "Varsayılan sayılar"), in QuestId order.
        static readonly (string Name, int Goal, Drop Reward)[] Table =
        {
            ("Çayırda 5 slime avla", 5, new Drop(50, 40, null)),
            ("3 kurt postu getir", 3, new Drop(80, 60, null)),
            ("1. katın koruyucusunu yen", 1, new Drop(300, 200, null)),
        };

        public static string Name(QuestId q) => Table[(int)q].Name;
        public static int Goal(QuestId q) => Table[(int)q].Goal;
        public static Drop Reward(QuestId q) => Table[(int)q].Reward;

        int _current;    // index of the first quest not handed in; Table.Length when all are done
        bool _accepted;  // the current one was accepted
        int _slimes;     // slimes killed since the hunt was accepted

        public Quests() { }
        /// <summary>A loaded save's raw state (the three fields below).</summary>
        public Quests(int index, bool accepted, int slimes) { _current = index; _accepted = accepted; _slimes = slimes; }

        // Raw state for Session.ToSave; everything else reads State and Progress.
        public int Index => _current;
        public bool Accepted => _accepted;
        public int Slimes => _slimes;

        /// <summary>The quest Yaşar talks about; null once all three are done.</summary>
        public QuestId? Current => _current < Table.Length ? (QuestId)_current : null;

        public QuestState State(QuestId q) =>
            (int)q < _current ? QuestState.Done
            : (int)q > _current ? QuestState.Locked
            : !_accepted ? QuestState.Available
            : Progress(q) >= Goal(q) ? QuestState.Ready : QuestState.Active;

        /// <summary>Toward Goal, never above it (tracker text "3/5"). 0 before the quest is accepted, Goal once done.</summary>
        public int Progress(QuestId q)
        {
            if ((int)q < _current) return Goal(q);
            if ((int)q > _current || !_accepted) return 0;
            int have = q switch
            {
                QuestId.SlimeHunt => _slimes,
                QuestId.WolfPelts => Session.Inventory.Count(ItemId.WolfPelt),
                _ => Session.BossDefeated ? 1 : 0,
            };
            return Math.Min(have, Goal(q));
        }

        public bool Accept()
        {
            if (Current == null || _accepted) return false;
            _accepted = true;
            return true;
        }

        /// <summary>Only when Ready: pays XP and gold once, takes the pelts, opens the next quest. levelsGained is for the level-up fx.</summary>
        public bool TurnIn(out int levelsGained)
        {
            levelsGained = 0;
            if (Current is not QuestId q || State(q) != QuestState.Ready) return false;
            if (q == QuestId.WolfPelts) Session.Inventory.Remove(ItemId.WolfPelt, Goal(q));
            Session.AddGold(Reward(q).Gold);
            levelsGained = Session.Progression.AddXp(Reward(q).Xp);
            _current++;
            _accepted = false;
            return true;
        }

        /// <summary>Every kill reports here; only slimes during the hunt count.</summary>
        public void OnKill(Foe foe)
        {
            if (foe == Foe.Slime && Current == QuestId.SlimeHunt && _accepted) _slimes++;
        }
    }
}
