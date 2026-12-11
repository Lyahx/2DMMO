namespace Game.Rules
{
    /// <summary>Every balance number from the spec's "Varsayılan sayılar" table and the stage-2 interview, in one place.</summary>
    public static class Tuning
    {
        public const int MaxGearPercent = 60; // crit chance and attack speed bonus caps
        public const float GearCritMultiplier = 1.5f, GearRegenDelay = 4f;
        public const int RespecPrice = 100;
        public const float FootworkCooldownMultiplier = 0.85f;
        // Hero (level 1)
        public const int HeroMaxHp = 100;
        public const int HeroAttack = 10;
        public static readonly float[] ComboMultipliers = { 1f, 1f, 1.6f }; // per combo step; length = combo length
        public const float HurtInvuln = 0.6f;       // after being hit; also what Health uses by default
        public const float InputBuffer = 0.3f;      // attack press held while swinging
        public const float ComboReset = 0.6f;       // idle time after a swing before the combo restarts
        public const float ComboStepForward = 0.3f; // units the hero steps per swing
        public const float HitRange = 1.05f;        // basic-attack hit area: units from the hero's centre to the target's side (1.4 to a slime's or archer's 0.35 body centre)...
        public const float HitArcDegrees = 120f;    // ...across this arc
        public const float AimAngleDegrees = 45f;   // aim assist half-angle
        public const float AimRange = 1.8f; // the swing reaches a 0.35 body's centre at 1.4 + the 0.3 step: further turned the hero to miss (checkpoint C)
        public static readonly float[] SwingDurations = { 0.28f, 0.28f, 0.38f }; // seconds per combo step
        public const float SwingHitAt = 0.35f;      // the hit lands this far into a swing (swing frame 1); the step forward ends here
        public const float ComboKnockback = 0.5f;   // units a combo hit pushes the target
        public const float HurtFlash = 0.15f;       // hero's red flash when hit
        public const float KnockbackTime = 0.12f;   // seconds a knockback push takes

        // Hit feel
        public const float HitStopNormal = 0.05f;   // real seconds the game freezes on a landed blow
        public const float HitStopHeavy = 0.08f;    // third combo hit, strong skills
        // Camera shakes: the camera's largest swing (units; a pixel is 1/24 u) and real seconds to fade out.
        public const float ShakeRoar = 0.15f, ShakeRoarTime = 0.5f;   // the boss roars (phase 2)
        public const float ShakeQuake = 0.08f, ShakeQuakeTime = 0.3f; // the boss's ring strike slams the ground
        public const float ShakeCrash = 0.05f, ShakeCrashTime = 0.15f; // a charging boar hits a wall
        public const float ShakePower = 0.04f, ShakePowerTime = 0.12f; // the hero's power strike lands
        public const float EnemyFlash = 0.1f;       // white flash on an enemy that was hit
        public const float EnemyFlashPeak = 0.7f;   // hit-stop freezes the flash at its peak: full white hid the sprite (checkpoint C)
        public const float SlashSeconds = 0.15f;    // sword trail stays this long
        public const float SlashHeight = 0.5f;      // trail floats this far above the hero's feet
        public const float SparkSeconds = 0.16f;    // 4 frames
        public const float NumberSeconds = 0.6f;    // damage number: rises and fades over this
        public const float NumberRise = 0.8f;       // units it rises

        // Potions (stage 4a)
        public const int StartPotions = 3;
        public const float PotionHealFraction = 0.4f; // of max health, rounded to the nearest whole point
        public const float PotionCooldown = 1f;       // game seconds, like the skill cooldowns
        public const int PotionPrice = 20;            // the shop (stage 4b)

        // Progression (stage 4b)
        public const int MaxLevel = 10;
        public const int XpPerLevel = 100;      // XP to the next level = level × this
        public const int HpPerLevel = 12;
        public const int AttackPerLevel = 2;
        public const int DashUnlockLevel = 2, SpinUnlockLevel = 4, PowerUnlockLevel = 6;
        public const int InventorySlots = 20;
        public const int MaxStack = 99;         // loot per slot; weapons and armor do not stack

        // Roll
        public const float RollDuration = 0.35f;   // invulnerable the whole time
        public const float RollDistance = 3f;
        public const float RollCooldown = 0.8f;

        // Skills
        public const float DashDistance = 5f;
        public const float DashTime = 0.2f;        // seconds the dash takes
        public const float DashHitRadius = 1f;     // enemies this close to the dashing hero are hit (once per dash)
        public const float DashMultiplier = 1.5f;
        public const float DashCooldown = 4f;
        public const float SpinRadius = 2f;
        public const float SpinMultiplier = 1.2f;
        public const float SpinCooldown = 6f;
        public const float PowerWindup = 0.5f;
        public const float PowerMultiplier = 3f;
        public const float PowerCooldown = 10f;
        public const float PowerKnockback = 6f;     // units the power strike launches its target
        public const float GuardBreakWindup = 0.25f, GuardBreakMultiplier = 2.2f, GuardBreakCooldown = 8f;
        public const float GuardBreakReach = 1.25f, GuardBreakLaunch = 2f;
        public const float GreatCleaveWindup = 0.46f, GreatCleaveMultiplier = 2.6f, GreatCleaveCooldown = 9f;
        public const float GreatCleaveReach = 2.10f, GreatCleaveArc = 210f, GreatCleaveStun = 0.65f;
        public const float KatanaDrawWindup = 0.11f, KatanaDrawMultiplier = 1.75f, KatanaDrawCooldown = 5f;
        public const float KatanaDrawReach = 1.65f, KatanaDrawArc = 88f, KatanaDrawStep = 0.8f;
        public const float RapierThrustCooldown = 4.5f, DaggerFlurryCooldown = 4f, ShieldBashCooldown = 7f, DualCrossCooldown = 5.5f;
        public const float DaggerFollowReach = 1.10f, DaggerFollowArc = 78f, DaggerFollowDamage = 0.38f, DaggerPassiveMultiplier = 1.25f;
        public const float ShieldBlockArc = 110f, ShieldBlockDamage = 0.35f;
        public const float SkillSwingTime = 0.3f;  // the spin, and the power strike's blow, play the swing this long
        public const float SpinFxSeconds = 0.25f;  // the spin ring stays on the ground this long

        // Enemies (EnemyProfile adds the numbers the spec leaves open: speeds, recover/hurt times, attack range)
        public const int SlimeHp = 30;
        public const int SlimeDamage = 6;
        public const float SlimeNotice = 5f;
        public const float SlimeWindup = 0.5f;
        public const int WolfHp = 50;
        public const int WolfDamage = 10;
        public const float WolfNotice = 7f;
        public const float WolfWindup = 0.35f;
        public const float GiveUpDistance = 12f; // from the spawn point
        public const float HomeArrive = 0.3f;    // Return ends inside this distance from home
        public const float RespawnSeconds = 30f;
        public const float GroupAlertRadius = 4f;     // a noticing enemy wakes its group mates this close
        public const float EliteAlertRadius = 6f;     // the elite group guarding the chest: whoever notices, all four come (5.66 apart at most)
        public const float ReturnHealPerSecond = 0.2f; // share of max health refilled per second while walking home
        public const float LungeContactSlack = 0.2f;  // a lunge lands when the bodies are this close past touching
        public const float EnemyHitKnockback = 1.2f;  // units a landed lunge pushes the hero
        public const float EnemyKnockbackTime = 0.15f; // seconds an enemy's knockback takes
        public const float LaunchTime = 0.5f;         // a launched enemy flies this long...
        public const float LaunchHeight = 1f;         // ...peaking this high
        public const float DeathFade = 0.4f;          // a dead enemy melts away over this
        public const float PathRefresh = 0.25f;       // seconds between NavMesh path updates in chase and return
        public const float DirectChaseRange = 2f;     // closer than this with a clear line, an enemy walks straight at its target
        public const float SeparationRadius = 0.8f;   // enemies closer than this push each other apart...
        public const float SeparationSpeed = 1.5f;    // ...at up to this speed (units/s) when right on top of each other
        public const float RenoticeDelay = 2f;        // after giving up on an unreachable hero, this long before noticing again

        // Fake players (the town's crowd)
        public const float FakeWalkSpeed = 3f;        // the hero's walk, give or take FakeSpeedSpread
        public const float FakeSpeedSpread = 0.15f;
        public const float FakeWaitMin = 2f, FakeWaitMax = 6f;   // idling at a wander point
        public const float FakeSitMin = 6f, FakeSitMax = 15f;    // sitting on a bench
        public const float FakeSitChance = 0.25f;     // of picking a free bench instead of a wander point
        public const float FakeSeparationRadius = 1.2f; // fake players closer than this push each other apart and step aside...
        public const float FakeSeparationSpeed = 3f;  // ...at up to this speed (a walker never closes in: FakePlayer.Avoid)

        // Floor 1 enemies
        public const int AlphaWolfHp = 150;
        public const int AlphaWolfDamage = 16;
        public const float AlphaWolfNotice = 7f;
        public const float AlphaWolfChase = 4.5f;
        public const float AlphaWolfWindup = 0.35f;
        public const int BoarHp = 80;
        public const int BoarDamage = 14;
        public const float BoarWindup = 0.6f;       // pawing the ground
        public const float BoarChargeRange = 6f;    // starts the windup inside this distance
        public const float BoarChargeSpeed = 9f;
        public const float BoarChargeMax = 8f;      // units a charge runs when it hits nothing
        public const float BoarStun = 1.5f;         // after charging into a wall or tree
        public const int ArcherHp = 50;
        public const int ArcherDamage = 10;         // per arrow
        public const float ArcherDraw = 0.6f;
        public const float ArcherRetreat = 3f;      // backs off when the hero is closer than this...
        public const float ArcherSafe = 5f;         // ...until this far
        public const float ArcherRange = 7f;        // draws inside this distance, walks in from farther
        public const float ArrowSpeed = 8f;
        public const float ArrowRange = 12f;        // flies this far when it hits nothing

        // Boss: tree guardian
        public const int BossHp = 940;
        public const float BossTelegraph = 0.8f;    // red ground marker before every strike
        public const float BossCooldown = 0.98f;    // between patterns
        public const float BossPhase2Cooldown = 0.55f; // cooldown multiplier after the roar
        public const float BossRoar = 1.2f;
        public const float BossConeDegrees = 90f;   // root strike: full angle ahead...
        public const float BossConeRange = 4f;      // ...this far
        public const int BossConeDamage = 27;
        public const float BossRingInner = 1.5f;    // ground slam hits between these distances
        public const float BossRingOuter = 4f;
        public const int BossRingDamage = 23;
        public const int BossRainPoints = 7;        // one right on the hero, the rest round it
        public const float BossRainRadius = 1f;
        public const float BossRainSpread = 3.2f;   // leaves space between adjacent drops
        public const int BossRainDamage = 20;
        public const int BossMaxRepeat = 2;         // same pattern at most this many times in a row
        public static readonly int[] BossWeights = { 1, 1, 1 };       // by BossPattern: cone, ring, rain
        public static readonly int[] BossWeightsPhase2 = { 1, 1, 0 }; // rain accompanies either main pattern

        // Travel (Stage 4a)
        public const float TravelFade = 0.3f;         // real seconds to black, and as long back from it
        public const float TeleportFxSeconds = 0.8f;  // the light column on arrival, mostly after the fade-in
        public const float HealFxSeconds = 0.6f;      // the potion's rising green crosses
        public const float LevelUpSeconds = 1.5f;     // the level-up's gold column and its "Seviye N!" over the head

        // Drops (Stage 4b): gold and items hop out of a kill or the chest and lie on the floor until the hero walks over them.
        public const float PickupLife = 60f;          // seconds on the floor...
        public const float PickupBlink = 5f;          // ...blinking for the last of them
        public const float PickupReach = 0.8f;        // the hero picks it up this close (flat distance)
        public const float PickupHopMin = 0.5f;       // it lands this far from where it fell, in a random direction...
        public const float PickupHopMax = 1.2f;
        public const float PickupHopTime = 0.35f;     // ...along an arc this long
        public const float PickupFxSeconds = 0.3f;    // the sparkle as it is picked up
        public const double EliteMaterialChance = 0.6, AlphaMaterialChance = 0.5, BossMaterialChance = 1.0; // the rare material of an elite, the alpha wolf, a floor boss (v1.5)
        // Gathering (v1.5): ore and herb nodes train the gather skill, 1..GatherSkillMax.
        public const int GatherSkillMax = 100;
        public const float GatherTimeSlow = 3f, GatherTimeFast = 1.5f; // seconds a gather takes at skill 1 and at the maximum, linear between
        public const float GatherRespawn = 240f;      // a used node comes back after this many Time.time seconds
        public const int GatherGainWindow = 30;       // a gather trains the skill (+1) while it is below node level + this
        // Repeatable floor bosses (v1.5.1): a beaten boss returns after this many seconds of play time; a repeat kill's Lifeheart is a coin flip.
        public const float BossRespawnSeconds = 1200f;
        public const double RepeatHeartChance = 0.5;
        // Mini bosses (v1.7.1): a beaten one is back after MiniBossRespawnSeconds of play time (and rolls again); between moves it chains
        // straight into the next with MiniBossChainChance; its Summon waits MiniBossSummonCooldown seconds; it gives up the chase at MiniBossLeash.
        public const float MiniBossRespawnSeconds = 600f, MiniBossSummonCooldown = 12f, MiniBossLeash = 24f;
        public const double MiniBossChainChance = 0.3;
        public const float MiniBossRangedTrim = 1.5f; // a ranged mini boss's reach is its elite's minus this: it stands inside the screen
        // Smithing (v1.6): professions have a skill 1..ProfessionSkillMax; a character holds MainProfessionSlots at once.
        public const int ProfessionSkillMax = 100, MainProfessionSlots = 2;
        public const float CraftSeconds = 2.5f, SmeltSecondsEach = 1f; // one piece at the anvil; each ingot at the smelter
        public const double CraftPrimaryScale = 1.15;  // a crafted piece's primary stat vs the guard piece it looks like (rounded up)
        public const double MasterArmorScale = 1.3;    // a unique armor piece's primary stat instead of CraftPrimaryScale (unique weapons keep it)
        public static readonly double[] FloorGearScale = { 1.0, 1.4, 1.8 }; // every rolled stat of a floor 1, 2, 3 piece (index floor - 1), rounded up; a crafted piece's primary also takes CraftPrimaryScale
        public const double MasterRecipeChance = 0.08; // an elite's chance (any floor) to drop a master recipe
        public const int CraftColorStep = 10;          // skill points per difficulty colour: orange below L+10, yellow below L+20, green below L+30, then gray
        public const double CraftFailOrange = 0.30, CraftFailYellow = 0.12, CraftFailGreen = 0.04; // an ingot never fails; gray never fails
        public const double CraftGreenGain = 0.5;      // a green craft teaches +1 this often (orange and yellow always, gray never)
        // A craft's rarity roll: below the first pair is Common, below the second Uncommon, below the third Rare, else Epic; each slides linearly from skill 1 to ProfessionSkillMax.
        public const double CommonBelowAt1 = 0.60, CommonBelowAtMax = 0.20, UncommonBelowAt1 = 0.90, UncommonBelowAtMax = 0.60, RareBelowAt1 = 0.985, RareBelowAtMax = 0.90;
        public const float WarnSeconds = 1.5f;        // a short HUD warning ("Envanter dolu")
        public const float SavedSeconds = 1.5f;       // the HUD's "Kaydedildi" in the corner after a save
        public const float DeathScreenSeconds = 2.5f; // real seconds of "Yenildin" before the travel to town
        public const double DeathGoldLoss = 0.10;     // share of the gold a death takes, rounded down

        // Settings (Stage 5a): the volumes' defaults, 0..100, before the player moves a slider (SettingsPanel)
        public const int MasterVolume = 100, SfxVolume = 70, MusicVolume = 70;
        public const float TitleSway = 6f;            // the title camera slides this far either side of the square...
        public const float TitleSwaySeconds = 40f;    // ...and back, once in this long
    }
}
