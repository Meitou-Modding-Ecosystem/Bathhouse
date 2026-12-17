using System.Globalization;
using Bathhouse.Bathing;
using GutenStructure.Localisation;

namespace Bathhouse.Customers;

/// <summary>
/// A visit's quality and its parts (docs/bathhouse.md "Quality and payment"): 1 less what lukewarm water, waiting, a soak cut short by cold, a
/// dirty tub, bathing without a towel, soap or robe and a long wait for tea took off, plus the building's decoration bonus (<see cref="Decorations"/>)
/// and the tub's size bonus (<see cref="SizeBonus"/>), from 0 to 1.
/// </summary>
public readonly record struct Quality(float Heat, float Wait, float Cold, float Dirt = 0, float NoTowel = 0, float NoSoap = 0, float NoRobe = 0,
    float LateTea = 0, float Decor = 0, float Size = 0)
{
    /// <summary>
    /// What each step up in bath size adds: a medium (or oil or blood) bath one step over the small, the large two.
    /// </summary>
    public const float SizeStep = 0.1f;

    /// <summary>
    /// What soaking without a robe takes off.
    /// </summary>
    public const float RobeWeight = 0.1f;

    /// <summary>
    /// What waiting more than two hours for tea before the bath takes off.
    /// </summary>
    public const float LateTeaWeight = 0.15f;

    /// <summary>
    /// What bathing without a towel takes off.
    /// </summary>
    public const float TowelWeight = 0.1f;

    /// <summary>
    /// What bathing without soap takes off.
    /// </summary>
    public const float SoapWeight = 0.1f;

    /// <summary>
    /// The most lukewarm water takes off (a soak all lukewarm).
    /// </summary>
    public const float HeatWeight = 0.5f;

    /// <summary>
    /// What each game hour of waiting at the counter takes off.
    /// </summary>
    public const float WaitPerHour = 0.15f;

    /// <summary>
    /// The most waiting takes off.
    /// </summary>
    public const float MostWait = 0.3f;

    /// <summary>
    /// What a soak cut short by cold water takes off.
    /// </summary>
    public const float ColdWeight = 0.3f;

    /// <summary>
    /// What a tub nobody scrubbed since its last bather takes off.
    /// </summary>
    public const float DirtWeight = 0.2f;

    /// <summary>
    /// The quality at or above which a customer pays the full price; under it, the price scaled by quality over this.
    /// </summary>
    public const float FullPay = 0.8f;

    /// <summary>
    /// The score before the cap: 1 less each part, plus the decoration and size bonuses, never below 0 (above 1 with bonuses; the rank counts it,
    /// <see cref="Standing"/>).
    /// </summary>
    public float Score => Math.Max(0, 1 - Heat - Wait - Cold - Dirt - NoTowel - NoSoap - NoRobe - LateTea + Decor + Size);

    /// <summary>
    /// The quality: the score, from 0 to 1.
    /// </summary>
    public float Total => Math.Min(1, Score);

    /// <summary>
    /// The size bonus of a kind of tub: <see cref="SizeStep"/> for each step up from the small bath (by seats: two seats one step, four two);
    /// 0 for no tub.
    /// </summary>
    public static float SizeBonus(TubKind? kind) => kind switch
    {
        null or TubKind.Small => 0,
        TubKind.Large => 2 * SizeStep,
        _ => SizeStep,
    };

    /// <summary>
    /// The parts of a visit that soaked <paramref name="soaked"/> hours, <paramref name="lukewarm"/> of them lukewarm, after waiting
    /// <paramref name="waited"/> hours, whether cold water ended it, whether its tub was dirty, whether it got a towel, soap and a robe, whether its
    /// tea came late, the decoration bonus of its building (<paramref name="decor"/>) and its tub's size bonus (<paramref name="size"/>).
    /// </summary>
    public static Quality Of(double soaked, double lukewarm, double waited, bool cold, bool dirty = false, bool towel = true, bool soap = true,
        bool robe = true, bool lateTea = false, float decor = 0, float size = 0)
    {
        float heat = soaked > 0 ? HeatWeight * (float)Math.Clamp(lukewarm / soaked, 0, 1) : 0;
        float wait = Math.Min(MostWait, WaitPerHour * (float)Math.Max(0, waited));
        return new Quality(heat, wait, cold ? ColdWeight : 0, dirty ? DirtWeight : 0, towel ? 0 : TowelWeight, soap ? 0 : SoapWeight,
            robe ? 0 : RobeWeight, lateTea ? LateTeaWeight : 0, decor, size);
    }

    /// <summary>
    /// What the customer pays of <paramref name="price"/>: all of it at <see cref="FullPay"/> or better, less below.
    /// </summary>
    public long Pay(long price) => (long)Math.Round(price * Math.Min(1, Total / FullPay));

    /// <summary>
    /// Only the parts that took something off, each with what it took ("waited -5%, no soap -10%"), then the decoration and size bonuses
    /// ("decorations +3%, bath size +20%"), as the review board's Why shows them beside its Quality column; "nothing amiss" when none did.
    /// </summary>
    public string Losses()
    {
        (string Name, float Lost)[] parts =
        [
            (ModText.Mark("lukewarm water"), Heat), (ModText.Mark("waited"), Wait), (ModText.Mark("cut short by cold water"), Cold),
            (ModText.Mark("dirty tub"), Dirt), (ModText.Mark("no towel"), NoTowel), (ModText.Mark("no soap"), NoSoap), (ModText.Mark("no robe"), NoRobe),
            (ModText.Mark("late tea"), LateTea),
        ];
        var lost = parts.Where(p => p.Lost > 0).Select(p => $"{ModText.Get(p.Name)} -{Percent(p.Lost)}%");
        if (Decor > 0) lost = lost.Append($"{ModText.Get("decorations")} +{Percent(Decor)}%");
        if (Size > 0) lost = lost.Append($"{ModText.Get("bath size")} +{Percent(Size)}%");

        string[] all = [.. lost];
        return all.Length == 0 ? ModText.Get("nothing amiss") : string.Join(", ", all);
    }

    /// <summary>
    /// A part as whole percent points.
    /// </summary>
    static string Percent(float part) => Math.Round(part * 100).ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// The parts as the debug row shows them.
    /// </summary>
    public override string ToString() =>
        $"{Total:P0} (heat -{Heat:P0}, wait -{Wait:P0}, cold -{Cold:P0}, dirty tub -{Dirt:P0}, no towel -{NoTowel:P0}, no soap -{NoSoap:P0}, "
        + $"no robe -{NoRobe:P0}, late tea -{LateTea:P0}, decor +{Decor:P0}, size +{Size:P0})";
}
