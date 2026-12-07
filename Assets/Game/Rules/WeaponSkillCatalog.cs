using System;
using System.Collections.Generic;

namespace Game.Rules
{
    public enum WeaponSkillMode { Strike, Advance, Retreat, Counter, Ward, Volley, Flurry, Sweep, Tremor }

    public sealed class WeaponSkillDefinition
    {
        public readonly Skill Id;
        public readonly WeaponStyle Style;
        public readonly string Name, ShortName, Detail;
        public readonly int Rank, Contacts;
        public readonly WeaponSkillMode Mode;
        public readonly float Cooldown, Windup, Recovery, Interval, Reach, Arc, Damage, Stagger, Step;

        internal WeaponSkillDefinition(Skill id, WeaponStyle style, int rank, string name, string shortName,
            string detail, WeaponSkillMode mode, float cooldown, float windup, float recovery, float reach,
            float arc, float damage, float stagger = 0f, float step = 0f, int contacts = 1, float interval = 0f)
        {
            Id = id;
            Style = style;
            Rank = rank;
            Name = name;
            ShortName = shortName;
            Detail = detail;
            Mode = mode;
            Cooldown = cooldown;
            Windup = windup;
            Recovery = recovery;
            Interval = interval;
            Reach = reach;
            Arc = arc;
            Damage = damage;
            Stagger = stagger;
            Step = step;
            Contacts = contacts;
        }
    }

    public sealed class WeaponPassiveDefinition
    {
        public readonly PassiveAbility Id;
        public readonly WeaponStyle Style;
        public readonly string Name, Detail;
        public readonly int Rank;

        internal WeaponPassiveDefinition(PassiveAbility id, WeaponStyle style, int rank, string name, string detail)
        {
            Id = id;
            Style = style;
            Rank = rank;
            Name = name;
            Detail = detail;
        }
    }

    /// <summary>Stil eğitimleri, temas zamanları ve vuruş geometrisi.</summary>
    public static class WeaponSkillCatalog
    {
        // Kayıt kimlikleri dizide enum sırasıyla tutulur.
        static readonly WeaponSkillDefinition[] Attacks =
        {
            new(Skill.VanguardCut, WeaponStyle.OneHanded, 1, "Öncü Kesimi", "Öncü",
                "Öne adım atıp dar bir yayı keser ve hedefleri kısa süre sendeletir.",
                WeaponSkillMode.Advance, 5.8f, .16f, .27f, 1.65f, 92f, 1.54f, stagger: .20f, step: .86f),
            new(Skill.TurningGuard, WeaponStyle.OneHanded, 2, "Dönen Siper", "Siper",
                "Önden gelen vuruşu karşılayıp yarım dairede misilleme yapar.",
                WeaponSkillMode.Counter, 7.5f, .43f, .27f, 1.75f, 160f, 1.86f, stagger: .28f),
            new(Skill.SilverLine, WeaponStyle.OneHanded, 3, "Gümüş Hat", "Hat",
                "Düz bir kesik dalgası salar. Dalga önündeki düşmanları delip geçer.",
                WeaponSkillMode.Volley, 8.6f, .26f, .24f, 4.1f, 17f, 2.08f),

            new(Skill.IronDescent, WeaponStyle.Greatsword, 1, "Demir İniş", "İniş",
                "Hazırlığın ardından dar bir alana ağır darbe indirir ve sersemletir.",
                WeaponSkillMode.Strike, 6.8f, .43f, .36f, 1.95f, 74f, 2.34f, stagger: .42f),
            new(Skill.FractureMarch, WeaponStyle.Greatsword, 2, "Yarık Yürüyüşü", "Yarık",
                "İleriye doğru art arda üç sarsıntı gönderir.",
                WeaponSkillMode.Tremor, 8.5f, .28f, .32f, 4.35f, 54f, .97f, stagger: .18f, contacts: 3, interval: .16f),
            new(Skill.CrownSweep, WeaponStyle.Greatsword, 3, "Taç Süpürüşü", "Taç",
                "Çevrende art arda iki geniş ve ağır kesiş yapar.",
                WeaponSkillMode.Sweep, 10.2f, .36f, .42f, 2.42f, 235f, 1.40f, stagger: .31f, contacts: 2, interval: .27f),

            new(Skill.PetalStep, WeaponStyle.Katana, 1, "Yaprak Adımı", "Yaprak",
                "Öne akıp geniş, alçak bir yayda tek kesiş yapar.",
                WeaponSkillMode.Advance, 5.4f, .13f, .21f, 1.58f, 126f, 1.43f, step: 1.16f),
            new(Skill.MoonReturn, WeaponStyle.Katana, 2, "Ay Dönüşü", "Ay",
                "Arayı açmak için geriye kayar ve önünde bir hilal keser.",
                WeaponSkillMode.Retreat, 6.9f, .15f, .25f, 2.20f, 119f, 1.58f, step: .87f),
            new(Skill.EchoBlossom, WeaponStyle.Katana, 3, "Yankı Çiçeği", "Yankı",
                "İlk geniş kesişi aynı yöne açılan iki gecikmeli kesiş izler.",
                WeaponSkillMode.Flurry, 8.8f, .17f, .22f, 1.86f, 119f, .91f, contacts: 3, interval: .19f),

            new(Skill.QuillLunge, WeaponStyle.Rapier, 1, "İleri Hamle", "Hamle",
                "Hızlı bir öne adımla dar bir hatta güçlü bir dürtüş yapar.",
                WeaponSkillMode.Advance, 5.8f, .14f, .23f, 2.20f, 24f, 1.64f, step: .95f),
            new(Skill.NeedleRiposte, WeaponStyle.Rapier, 2, "İğne Misillemesi", "İğne",
                "Önden gelen darbeyi zamanında karşılayıp uzun bir dürtüşle yanıt verir.",
                WeaponSkillMode.Counter, 7.0f, .32f, .24f, 2.45f, 43f, 2.28f, stagger: .28f),
            new(Skill.PiercingTempo, WeaponStyle.Rapier, 3, "Delici Tempo", "Delici",
                "Tek bir dar hat boyunca üç hızlı dürtüş yapar.",
                WeaponSkillMode.Flurry, 8.4f, .13f, .20f, 2.30f, 33f, .95f, contacts: 3, interval: .10f),

            new(Skill.ShadeStep, WeaponStyle.Dagger, 1, "Gölge Adımı", "Gölge",
                "Geriye sıçrayıp takip eden hedeflere kısa bir kesik bırakır.",
                WeaponSkillMode.Retreat, 5.9f, .10f, .19f, 1.78f, 118f, 1.33f, step: .76f),
            new(Skill.ViperFan, WeaponStyle.Dagger, 2, "Engerek Yelpazesi", "Engerek",
                "Üç hançeri geniş bir yelpazede aynı anda savurur.",
                WeaponSkillMode.Volley, 7.2f, .18f, .23f, 3.75f, 66f, 1.24f),
            new(Skill.TwinFang, WeaponStyle.Dagger, 3, "Çifte Diş", "Diş",
                "Kısa bir hamleyle yaklaşır ve üç hızlı kesiş yapar.",
                WeaponSkillMode.Flurry, 8.2f, .09f, .19f, 1.35f, 96f, .80f, step: .47f, contacts: 3, interval: .10f),

            new(Skill.RampartMarch, WeaponStyle.Shield, 1, "Burç Yürüyüşü", "Burç",
                "Kalkanla öne hamle yapıp geniş bir yayı sersemletir.",
                WeaponSkillMode.Advance, 6.5f, .21f, .31f, 1.56f, 129f, 1.42f, stagger: .57f, step: .95f),
            new(Skill.AegisPulse, WeaponStyle.Shield, 2, "Siper Nabzı", "Nabız",
                "Kalkan duruşunda hasarı azaltır, ardından çevresine bir darbe yayar.",
                WeaponSkillMode.Ward, 8.2f, .56f, .34f, 1.90f, 360f, 1.24f, stagger: .40f),
            new(Skill.LastBastion, WeaponStyle.Shield, 3, "Son Tabya", "Tabya",
                "Önden gelen darbeyi karşılar ve geniş bir kalkan misillemesi yapar.",
                WeaponSkillMode.Counter, 9.8f, .48f, .37f, 1.72f, 142f, 1.93f, stagger: .76f),

            new(Skill.ScissorDash, WeaponStyle.DualWield, 1, "Makas Atılışı", "Makas",
                "Öne hamle sırasında iki kılıçla peş peşe çapraz kesiş yapar.",
                WeaponSkillMode.Advance, 6.0f, .14f, .24f, 1.62f, 114f, .97f, step: 1.05f, contacts: 2, interval: .13f),
            new(Skill.ReversalWeave, WeaponStyle.DualWield, 2, "Ters Ritim", "Ritim",
                "Geriye kayıp önündeki takipçileri iki kılıçla tarar.",
                WeaponSkillMode.Retreat, 7.1f, .15f, .23f, 2.02f, 142f, .89f, step: .81f, contacts: 2, interval: .12f),
            new(Skill.TwinTempest, WeaponStyle.DualWield, 3, "İkiz Fırtına", "Fırtına",
                "İki kılıcı döndürüp çevrendeki düşmanlara üç kez vurur.",
                WeaponSkillMode.Sweep, 9.7f, .20f, .31f, 1.84f, 360f, .93f, contacts: 3, interval: .16f),
        };

        static readonly WeaponPassiveDefinition[] Training =
        {
            new(PassiveAbility.VanguardDiscipline, WeaponStyle.OneHanded, 1, "Öncü Disiplini",
                "Yeni tek elli kılıç becerilerinin bekleme süresi %10 kısalır."),
            new(PassiveAbility.MeasuredBreath, WeaponStyle.OneHanded, 2, "Ölçülü Nefes",
                "Tek elli kılıcın normal kombodaki üçüncü vuruşu %12 daha fazla hasar verir."),

            new(PassiveAbility.HammerWeight, WeaponStyle.Greatsword, 1, "Çekiç Ağırlığı",
                "Yeni büyük kılıç becerileri %20 daha uzun sersemletir."),
            new(PassiveAbility.StoneIntent, WeaponStyle.Greatsword, 2, "Taş İrade",
                "Büyük kılıç becerisi hazırlanırken alınan geri savrulma %30 azalır."),

            new(PassiveAbility.PaperSilk, WeaponStyle.Katana, 1, "İpek Duruş",
                "Katana kuşanıldığında kaçışın bekleme süresi %12 kısalır."),
            new(PassiveAbility.Afterimage, WeaponStyle.Katana, 2, "Art İz",
                "Ay Dönüşü'nün bekleme süresi %15 kısalır."),

            new(PassiveAbility.LongMeasure, WeaponStyle.Rapier, 1, "Uzun Ölçü",
                "Raşpiyer becerilerinin menzili %12 artar."),
            new(PassiveAbility.ExactPoint, WeaponStyle.Rapier, 2, "Tam Nokta",
                "Raşpiyer becerilerinin kritik şansı 8 puan artar."),

            new(PassiveAbility.SoftLanding, WeaponStyle.Dagger, 1, "Sessiz İniş",
                "Hançer kuşanıldığında kaçış mesafesi %15 artar."),
            new(PassiveAbility.DeepFang, WeaponStyle.Dagger, 2, "Derin Diş",
                "Hançer becerilerinin her vuruşu %10 daha fazla hasar verir."),

            new(PassiveAbility.TowerFooting, WeaponStyle.Shield, 1, "Kule Duruşu",
                "Kalkanla karşılanan vuruşlarda hasar azaltma 10 puan artar."),
            new(PassiveAbility.GuardedResolve, WeaponStyle.Shield, 2, "Siper Kararlılığı",
                "Her kalkan becerisinin ilk başarılı bloğu azami canın %4'ünü yeniler."),

            new(PassiveAbility.MatchedTempo, WeaponStyle.DualWield, 1, "Eş Ritim",
                "Çift kılıcın çok vuruşlu becerilerinde vuruş aralığı %15 kısalır."),
            new(PassiveAbility.ClosingPair, WeaponStyle.DualWield, 2, "Son İkili",
                "Çift kılıcın çok vuruşlu becerilerinde son vuruş %20 daha çok hasar verir."),
        };

        public static IReadOnlyList<WeaponSkillDefinition> All { get; } = Array.AsReadOnly(Attacks);
        public static IReadOnlyList<WeaponPassiveDefinition> Passives { get; } = Array.AsReadOnly(Training);

        public static WeaponSkillDefinition Find(Skill skill)
        {
            int index = (int)skill - (int)Skill.VanguardCut;
            return (uint)index < Attacks.Length ? Attacks[index] : null;
        }

        public static WeaponPassiveDefinition Find(PassiveAbility passive)
        {
            int index = (int)passive - (int)PassiveAbility.VanguardDiscipline;
            return (uint)index < Training.Length ? Training[index] : null;
        }
    }
}
