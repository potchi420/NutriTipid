using NutriTipid.Web.Services;

namespace NutriTipid.Web.Models;

// The JSON the clinic pages read. Property names go out camelCased.

public class ClinicListDto
{
    /// <summary>Only students who consented to clinic sharing.</summary>
    public List<ClinicPatientRow> Patients { get; set; } = new();
    /// <summary>Count of consented students (before any search).</summary>
    public int Sharing { get; set; }
    /// <summary>Count of all active students. No names of the others are sent.</summary>
    public int TotalStudents { get; set; }
}

public class ClinicPatientRow
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Initials { get; set; } = string.Empty;
    public string Color { get; set; } = string.Empty;
    public double Budget { get; set; }
    public double? Bmi { get; set; }
    public string[]? BmiCat { get; set; }
    public double? LatestKg { get; set; }
    /// <summary>Latest logged week, null when nothing is planned or logged.</summary>
    public ClinicSummary? Summary { get; set; }
}

public class ClinicReportDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Initials { get; set; } = string.Empty;
    public string Color { get; set; } = string.Empty;
    public double Budget { get; set; }
    public int KcalTarget { get; set; }
    public int ProteinGoal { get; set; }
    public double? Bmi { get; set; }
    public string[]? BmiCat { get; set; }
    public List<ClinicWeight> Weight { get; set; } = new();
    public double WeightDelta { get; set; }
    /// <summary>Up to four weeks, oldest first.</summary>
    public List<ClinicWeek> Weeks { get; set; } = new();
    /// <summary>When this view was written to the access log.</summary>
    public DateTime LoggedAt { get; set; }
    public string Viewer { get; set; } = string.Empty;
}

public class ClinicWeight
{
    public string Label { get; set; } = string.Empty;
    public double Kg { get; set; }
}

public class ClinicWeek
{
    public string Label { get; set; } = string.Empty;
    public ClinicSummary? Summary { get; set; }
    public List<ClinicPlanDay> Plan { get; set; } = new();
}

public class ClinicPlanDay
{
    public string Day { get; set; } = string.Empty;
    public List<string> Dishes { get; set; } = new();
    public double Total { get; set; }
}

public class ClinicLogRow
{
    public string Patient { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public DateTime At { get; set; }
}
