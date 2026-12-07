using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using Game.Rules;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>Composes worn equipment into the hero's selected body frame. The single renderer keeps the existing shadow,
/// hit flash, mirroring and death pose. The source sprites remain available for the standard look and fake players.</summary>
sealed class HeroEquipmentVisual : IDisposable
{
    const string FramesPath = "Equipment/Worn/GuardFrames";
    const int Head = 1, Chest = 2, Sword = 3;
    const int Edge = 1, Ridge = 2, Band = 3, Visor = 4, Stone = 5, Optional = 6;
    const int PlateLit = 7, PlateShadow = 8, Vent = 9;
    const int Original = 0, BareHand = -1, Leather = 5, Chain = 6, Steel = 5, Forest = 9;
    const int Greatsword = 13, Katana = 17, Rapier = 21, Dagger = 25, Shield = 29;
    const int GreatBlade = 5, KatanaBlade = 6, RapierBlade = 7, DaggerCarry = 8, DaggerJab = 9;
    const int ShieldCarry = 10, ShieldBash = 11, SecondSwordCarry = 12, SecondSwordCut = 13, SecondSwordCross = 14, MainSwordGuard = 15;
    const int ReplaceBlade = 16, FrameStride = 17;

    readonly Dictionary<(Sprite source, WeaponStyle motion, int blade, int offhand), Sprite> composed = new();
    (int head, int chest, int sword, int offhand) appearance;
    static Dictionary<string, Frame> frames;
    static readonly Dictionary<WeaponStyle, Dictionary<string, Frame>> familyFrames = new();

    sealed class Frame
    {
        public readonly int Width, Height;
        public readonly byte[] Pixels;

        public Frame(BinaryReader reader)
        {
            Width = reader.ReadUInt16();
            Height = reader.ReadUInt16();
            if (Width is not (64 or 96) || Height is not (64 or 72)) throw new InvalidDataException();
            Pixels = reader.ReadBytes(Width * Height * FrameStride);
            if (Pixels.Length != Width * Height * FrameStride) throw new EndOfStreamException();
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ClearFrameData()
    {
        frames = null;
        familyFrames.Clear();
    }

    static Dictionary<string, Frame> LoadFrames(string path)
    {
        var result = new Dictionary<string, Frame>(StringComparer.Ordinal);
        var asset = Resources.Load<TextAsset>(path);
        if (asset == null) return result;
        try
        {
            using var packed = new MemoryStream(asset.bytes);
            using var raw = new DeflateStream(packed, CompressionMode.Decompress);
            using var input = new BinaryReader(raw);
            if (new string(input.ReadChars(4)) != "WEQ3") return result;
            int count = input.ReadUInt16();
            for (int i = 0; i < count; i++) result.Add(input.ReadString(), new Frame(input));
        }
        catch (Exception error) when (error is IOException or InvalidDataException or ArgumentException)
        {
            result.Clear();
        }
        return result;
    }

    static Frame FamilyFrame(WeaponStyle motion, string source)
    {
        if (motion == WeaponStyle.OneHanded) return null;
        if (!familyFrames.TryGetValue(motion, out var set))
        {
            set = LoadFrames($"Equipment/Worn/Families/{motion}");
            familyFrames.Add(motion, set);
        }
        return set.TryGetValue($"{motion}/{source}", out var frame) ? frame : null;
    }

    public Sprite Resolve(Sprite source, Inventory inventory, WeaponStyle? attackStyle = null, int attackVariant = 0)
    {
        if (source == null || inventory == null) return source;
        var look = Appearance(inventory);
        if (look != appearance)
        {
            Dispose();
            appearance = look;
        }

        bool swing = source.name.Contains("_swing_", StringComparison.Ordinal);
        if (look.head == Original && look.chest == Original && look.offhand == BareHand && look.sword == BareHand && !swing)
            return source;
        WeaponStyle primary = inventory.PrimaryStyle;
        if (swing) attackStyle ??= primary;
        WeaponStyle motion = swing
            ? attackStyle.Value
            : primary == WeaponStyle.OneHanded ? inventory.SecondaryStyle ?? primary : primary;
        int bladeChannel = MainChannel(look.sword, attackStyle, attackVariant, swing);
        int offhandChannel = OffhandChannel(look.offhand, swing ? attackStyle : null, attackVariant);
        var key = (source, motion, bladeChannel, offhandChannel);
        if (composed.TryGetValue(key, out var previous)) return previous;
        var frame = FamilyFrame(motion, source.name);
        bool familyPose = frame != null;
        if (!familyPose)
        {
            frames ??= LoadFrames(FramesPath);
            if (!frames.TryGetValue(source.name, out frame)) return source;
        }
        if (source.rect.width != frame.Width || source.rect.height != frame.Height || source.pixelsPerUnit != 48f)
            return source;

        var pixels = new Color32[frame.Width * frame.Height];
        bool changed = familyPose;
        bool rearView = source.name.StartsWith("hero_up_", StringComparison.Ordinal) ||
            source.name.StartsWith("hero_diagup_", StringComparison.Ordinal);
        bool behind = rearView && offhandChannel is DaggerCarry or ShieldCarry or SecondSwordCarry;
        bool removeOldBlade = swing && (bladeChannel is RapierBlade or MainSwordGuard);
        for (int i = 0, offset = 0; i < pixels.Length; i++, offset += FrameStride)
        {
            var original = new Color32(frame.Pixels[offset], frame.Pixels[offset + 1], frame.Pixels[offset + 2], frame.Pixels[offset + 3]);
            int flags = frame.Pixels[offset + 4];
            int part = flags & 3, detail = flags >> 2;
            int style = part == Head ? look.head : part == Chest ? look.chest : part == Sword ? look.sword : Original;
            var shaded = original;
            int bladePixel = bladeChannel == 0 ? 0 : frame.Pixels[offset + bladeChannel];
            if (bladePixel != 0)
                shaded = swing && (bladeChannel is GreatBlade or KatanaBlade)
                    ? BladeColor(look.sword, bladePixel)
                    : WeaponColor(look.sword, bladePixel);
            else if (swing && (style == BareHand || removeOldBlade && frame.Pixels[offset + ReplaceBlade] != 0 ||
                bladeChannel != 0 && part == Sword && (detail != Band || removeOldBlade)))
                shaded = new Color32(0, 0, 0, 0);
            else if (style > Original) shaded = Shade(original, part, detail, style);
            int secondPixel = offhandChannel == 0 ? 0 : frame.Pixels[offset + offhandChannel];
            if (secondPixel != 0 && (!behind || shaded.a == 0))
                shaded = WeaponColor(look.offhand, secondPixel);
            pixels[i] = shaded;
            changed |= original.r != shaded.r || original.g != shaded.g || original.b != shaded.b || original.a != shaded.a;
        }
        if (!changed) return source;

        var texture = new Texture2D(frame.Width, frame.Height, TextureFormat.RGBA32, false)
        {
            name = source.name + (familyPose ? $"_{motion}" : "") + "_equipment",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.DontSave,
        };
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        var pivot = new Vector2(source.pivot.x / source.rect.width, source.pivot.y / source.rect.height);
        var sprite = Sprite.Create(texture, new Rect(0, 0, frame.Width, frame.Height), pivot, source.pixelsPerUnit, 0, SpriteMeshType.FullRect);
        sprite.name = texture.name;
        sprite.hideFlags = HideFlags.DontSave;
        composed.Add(key, sprite);
        return sprite;
    }

    static int MainChannel(int sword, WeaponStyle? attackStyle, int variant, bool swing)
    {
        if (sword == BareHand) return 0;
        if (attackStyle is WeaponStyle.Shield or WeaponStyle.Dagger || attackStyle == WeaponStyle.DualWield && variant == 1)
            return MainSwordGuard;
        return sword >= Rapier ? RapierBlade : sword >= Katana ? KatanaBlade :
            sword >= Greatsword ? GreatBlade : swing ? 0 : MainSwordGuard;
    }

    static int OffhandChannel(int style, WeaponStyle? attackStyle, int variant)
    {
        if (style == BareHand) return 0;
        if (style >= Shield) return attackStyle == WeaponStyle.Shield ? ShieldBash : ShieldCarry;
        if (style >= Dagger) return attackStyle == WeaponStyle.Dagger ? DaggerJab : DaggerCarry;
        if (attackStyle != WeaponStyle.DualWield) return SecondSwordCarry;
        return variant == 2 ? SecondSwordCross : variant == 1 ? SecondSwordCut : SecondSwordCarry;
    }

    static (int head, int chest, int sword, int offhand) Appearance(Inventory inventory)
    {
        var head = inventory.Equipped(EquipmentSlot.Head);
        var chest = inventory.Equipped(EquipmentSlot.Chest);
        var sword = inventory.Equipped(EquipmentSlot.MainHand);
        return (head is ItemInstance helmet ? 1 + (int)helmet.Rarity : Original,
            (chest is ItemInstance worn ? Items.WornAs(worn.Id) : (ItemId?)null) switch
            {
                ItemId.GuardChest => 1 + (int)chest.Value.Rarity,
                ItemId.LeatherArmor => Leather,
                ItemId.ChainArmor => Chain,
                _ => Original,
            },
            WeaponLook(sword), WeaponLook(inventory.Equipped(EquipmentSlot.OffHand)));
    }

    static int WeaponLook(ItemInstance? item)
    {
        if (item is not ItemInstance weapon) return BareHand;
        int family = Items.WornAs(weapon.Id) switch
        {
            ItemId.SteelSword => Steel,
            ItemId.ForestSword => Forest,
            ItemId.GuardGreatsword => Greatsword,
            ItemId.GuardKatana => Katana,
            ItemId.GuardRapier => Rapier,
            ItemId.GuardDagger => Dagger,
            ItemId.GuardShield => Shield,
            _ => Original,
        };
        return family + (int)weapon.Rarity;
    }

    static int WeaponTier(int style) => style >= Steel ? (style - 1) % 4 : style;

    static Color32 WeaponColor(int style, int detail)
    {
        int tier = WeaponTier(style);
        var outline = new Color32(33, 28, 43, 255);
        var shine = new Color32(235, 235, 220, 255);
        var dark = new Color32(58, 46, 68, 255);
        Color32 face = style >= Shield ? new Color32(82, 120, 158, 255)
            : style >= Dagger ? new Color32(132, 158, 150, 255)
            : style >= Rapier ? new Color32(160, 176, 192, 255)
            : style >= Forest && style < Greatsword ? new Color32(114, 154, 135, 255)
            : new Color32(144, 155, 174, 255);
        if (tier >= 2) face = Blend(face, tier == 2 ? new Color32(93, 158, 211, 255) : new Color32(166, 132, 197, 255), .45f, 255);
        Color32 trim = tier == 0 ? new Color32(142, 117, 105, 255)
            : tier == 3 ? new Color32(207, 167, 224, 255)
            : new Color32(220, 180, 108, 255);
        return detail switch
        {
            Edge => outline,
            Vent => dark,
            Ridge => Blend(face, shine, .74f, 255),
            Band => trim,
            Optional => tier >= 2 ? Blend(trim, shine, .34f, 255) : face,
            Stone => tier >= 2 ? Blend(face, shine, .43f, 255) : trim,
            PlateLit => Blend(face, shine, .26f, 255),
            _ => Blend(dark, face, .82f, 255),
        };
    }

    static Color32 BladeColor(int style, int detail)
    {
        if (detail == Edge) return new Color32(32, 29, 45, 255);
        if (detail == Ridge) return new Color32(223, 231, 237, 255);
        return (style - (style >= Katana ? Katana : Greatsword)) switch
        {
            0 => new Color32(122, 128, 150, 255),
            1 => new Color32(148, 153, 172, 255),
            2 => new Color32(113, 150, 190, 255),
            _ => new Color32(159, 140, 182, 255),
        };
    }

    static Color32 Shade(Color32 original, int part, int detail, int style)
    {
        int tier = part == Sword ? WeaponTier(style) : Mathf.Min(style - 1, 3);
        if (detail == Optional && tier < 2) return original;
        var edge = new Color32(34, 28, 45, 255);
        if (part == Head && detail == Edge) return edge;
        if (part == Head && (detail == Visor || detail == Vent)) return new Color32(43, 39, 57, 255);

        Color32 metal = tier switch
        {
            0 => new Color32(109, 110, 126, 255),
            1 => new Color32(136, 149, 158, 255),
            2 => new Color32(96, 126, 161, 255),
            _ => new Color32(94, 81, 130, 255),
        };
        if (part == Sword)
        {
            if (style >= Rapier) metal = WeaponColor(style, PlateLit);
            else if (style >= Greatsword) metal = BladeColor(style, 10);
            else if (style >= Forest) metal = new Color32(116, 162, 135, 255);
            else if (style >= Steel && tier < 2) metal = new Color32(156, 169, 188, 255);
        }
        else if (part == Chest && style == Leather) metal = new Color32(121, 87, 65, 255);
        else if (part == Chest && style == Chain) metal = new Color32(127, 135, 153, 255);

        Color32 trim = tier switch
        {
            0 => new Color32(148, 141, 139, 255),
            1 => new Color32(174, 158, 121, 255),
            2 => new Color32(221, 185, 106, 255),
            _ => new Color32(203, 179, 224, 255),
        };
        if (part == Sword && style >= Forest && style < Greatsword && tier < 2) trim = new Color32(169, 187, 114, 255);
        Color32 gleam = new Color32(232, 233, 228, 255);
        if (detail == PlateLit) return Blend(metal, gleam, .28f, 255);
        if (detail == PlateShadow) return Blend(edge, metal, .72f, 255);
        if (detail == Stone && tier >= 2)
            return tier == 2 ? new Color32(89, 168, 231, 255) : new Color32(173, 116, 222, 255);
        if (detail == Band || detail == Optional)
            return detail == Optional || part == Head ? trim : Blend(metal, trim, .67f, original.a);
        if (detail == Ridge)
            return Blend(metal, gleam, part == Head ? .54f : .47f, part == Head ? (byte)255 : original.a);

        int light = (original.r * 54 + original.g * 183 + original.b * 19) / 256;
        if (part == Head)
            return Blend(metal, gleam, Mathf.InverseLerp(50, 235, light) * .35f, 255);
        return light < 123
            ? Blend(edge, metal, Mathf.InverseLerp(23, 123, light), original.a)
            : Blend(metal, gleam, Mathf.InverseLerp(123, 249, light) * .68f, original.a);
    }

    static Color32 Blend(Color32 a, Color32 b, float t, byte alpha)
    {
        var color = Color32.Lerp(a, b, t);
        color.a = alpha;
        return color;
    }

    public void Dispose()
    {
        foreach (var sprite in composed.Values)
        {
            Release(sprite.texture);
            Release(sprite);
        }
        composed.Clear();
    }

    static void Release(Object value)
    {
#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            Object.DestroyImmediate(value);
            return;
        }
#endif
        Object.Destroy(value);
    }
}
