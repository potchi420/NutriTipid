using NutriTipid.Web.Services;

namespace NutriTipid.Web.Models;

/// <summary>The weigh-in log as the progress page reads it, with the server's reading of the trend.</summary>
public class ProgressDto
{
    public string Today { get; set; } = string.Empty;
    /// <summary>The profile's target weight, null when none is saved.</summary>
    public double? TargetKg { get; set; }
    /// <summary>The profile's goal (lose, hold or gain) and weight, which a weigh-in can change. Null without a profile.</summary>
    public string? Goal { get; set; }
    public double? WeightKg { get; set; }
    public List<WeighInDto> Entries { get; set; } = new();
    public WeightCallResult? Call { get; set; }
    public WeightNoteResult? Note { get; set; }
}

/// <summary>One weigh-in in the shape of the old "nutritipid-weight" entries.</summary>
public class WeighInDto
{
    public string Date { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public double Kg { get; set; }
}

public class WeighInRequest
{
    public double? Kg { get; set; }
    /// <summary>True after "Save anyway" on a change of more than 2 kg.</summary>
    public bool Confirmed { get; set; }
}
