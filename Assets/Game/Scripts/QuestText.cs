using Game.Rules;

// Every quest line the player reads, in one place: Yaşar's talk and choices for where the quests stand, and the HUD tracker's
// goal line. Names, goals and rewards live in Quests (in QuestId order, like these tables).
public static class QuestText
{
    public const string Take = "Görevi al", HandIn = "Teslim et", Bye = "Hoşça kal";

    static readonly string[][] Offer =
    {
        new[] { "Çayırdaki slime'lar yolları bastı.", "5 tanesini avlarsan ödülünü veririm." },
        new[] { "Kurtlar sürüleri korkutuyor.", "Bana 3 kurt postu getir." },
        new[] { "Ağaç Koruyucu kulenin yolunu tutuyor.", "Onu yenersen kasaba sana borçlu kalır." },
    };
    static readonly string[] Reminder = // {0}: the tracker's line
    {
        "Slime avı nasıl gidiyor? {0}",
        "Postlar ne âlemde? {0}",
        "Ağaç Koruyucu hâlâ ayakta. Dikkatli ol!",
    };
    static readonly string[] Thanks =
    {
        "Çayır rahatladı, eline sağlık! Al bakalım.",
        "Tam istediğim gibi postlar. Hak ettin.",
        "Koruyucuyu yendin ha! Bu ödül senin.",
    };
    const string AllDone = "Sayende kasaba huzurlu. Şimdilik başka işim yok.";

    /// <summary>What Yaşar says and offers now: the next quest (take it), how it goes (bye), hand it in, or all done (bye).</summary>
    public static (string[] lines, string[] choices) Talk(Quests quests)
    {
        if (quests.Current is not QuestId q) return (new[] { AllDone }, new[] { Bye });
        return quests.State(q) switch
        {
            QuestState.Available when q == QuestId.Guardian && Session.BossDefeated =>
                (new[] { "Ağaç Koruyucu'yu yendiğini duydum.", "Kasaba sana borçlu. Gel, ödülünü al." }, new[] { Take, Bye }),
            QuestState.Available => (Offer[(int)q], new[] { Take, Bye }),
            QuestState.Ready => (new[] { Thanks[(int)q] }, new[] { HandIn, Bye }),
            _ => (new[] { string.Format(Reminder[(int)q], Track(quests)) }, new[] { Bye }),
        };
    }

    /// <summary>The tracker's goal line for a taken quest ("Slime 3/5", "Yaşar'a dön" once Ready); null: none taken, no tracker.</summary>
    public static string Track(Quests quests)
    {
        if (quests.Current is not QuestId q) return null;
        var state = quests.State(q);
        if (state == QuestState.Ready) return "Yaşar'a dön";
        if (state != QuestState.Active) return null;
        return q switch
        {
            QuestId.SlimeHunt => $"Slime {quests.Progress(q)}/{Quests.Goal(q)}",
            QuestId.WolfPelts => $"Kurt postu {quests.Progress(q)}/{Quests.Goal(q)}",
            _ => "Ağaç koruyucuyu yen",
        };
    }
}
