using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace FactoryMms.Application.DTOs.Ai;

// ─── Shared ───────────────────────────────────────────────────────────────────

/// <summary>
/// Advisory AI service status response.
/// </summary>
public class AiStatusDto
{
    public string Status { get; set; } = "";
    public string Version { get; set; } = "";
    public bool ModelsLoaded { get; set; }
    public List<string> Capabilities { get; set; } = new();
    public bool IsAvailable { get; set; }
}

// ─── Forecast ─────────────────────────────────────────────────────────────────

/// <summary>
/// Per-material transaction point sent to the AI service.
/// All quantities are in the material's own unit — never cross-unit sums.
/// </summary>
public class AiTransactionPoint
{
    public string Date { get; set; } = "";
    public string TransactionType { get; set; } = "";
    public double Quantity { get; set; }
    public double QuantityAfter { get; set; }
}

public class AiForecastRequest
{
    public string MaterialId { get; set; } = "";
    public string MaterialCode { get; set; } = "";
    public string UnitAbbreviation { get; set; } = "";
    public double CurrentStock { get; set; }
    public double MinimumStock { get; set; }
    public List<AiTransactionPoint> History { get; set; } = new();
    public int ForecastDays { get; set; } = 30;
}

public class AiForecastPoint
{
    public string Date { get; set; } = "";
    public double PredictedOut { get; set; }
    public double LowerBound { get; set; }
    public double UpperBound { get; set; }
}

public class AiForecastResponse
{
    public string MaterialId { get; set; } = "";
    public string MaterialCode { get; set; } = "";
    public string UnitAbbreviation { get; set; } = "";
    public int ForecastDays { get; set; }
    public string ModelVersion { get; set; } = "";
    public double Confidence { get; set; }
    public double AvgDailyOut { get; set; }
    public double AvgDailyIn { get; set; }
    public int? EstimatedDaysUntilStockout { get; set; }
    public List<AiForecastPoint> Points { get; set; } = new();
    public string AdvisoryNote { get; set; } = "";
}

/// <summary>
/// Paginated wrapper for the GET /api/v1/ai/forecast list endpoint.
/// Advisory only — never reflects committed stock or approved quantities.
/// </summary>
public class AiForecastListResult
{
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalCount { get; set; }
    public int TotalPages { get; set; }
    public List<AiForecastResponse> Items { get; set; } = new();
    public string AdvisoryNote { get; set; } = "";
}


// ─── Reorder Suggestions ──────────────────────────────────────────────────────

public class AiMaterialSummary
{
    public string MaterialId { get; set; } = "";
    public string MaterialCode { get; set; } = "";
    public string MaterialName { get; set; } = "";
    public string UnitAbbreviation { get; set; } = "";
    public double CurrentStock { get; set; }
    public double MinimumStock { get; set; }
    public double? MaximumStock { get; set; }
    [JsonPropertyName("avg_daily_out_30d")]
    public double AvgDailyOut30d { get; set; }
    public string StockStatus { get; set; } = "";
}

public class AiReorderSuggestionsRequest
{
    public List<AiMaterialSummary> Materials { get; set; } = new();
}

public class AiReorderSuggestion
{
    public string MaterialId { get; set; } = "";
    public string MaterialCode { get; set; } = "";
    public string MaterialName { get; set; } = "";
    public string UnitAbbreviation { get; set; } = "";
    public double CurrentStock { get; set; }
    public double SuggestedReorderQuantity { get; set; }
    public string Priority { get; set; } = "";
    public double? EstimatedDaysCoverage { get; set; }
    public string Reason { get; set; } = "";
}

public class AiReorderSuggestionsResponse
{
    public string GeneratedAt { get; set; } = "";
    public int SuggestionCount { get; set; }
    public List<AiReorderSuggestion> Suggestions { get; set; } = new();
    public string AdvisoryNote { get; set; } = "";
}

// ─── Anomalies ────────────────────────────────────────────────────────────────

public class AiAnomalyCheckRequest
{
    public string MaterialId { get; set; } = "";
    public string MaterialCode { get; set; } = "";
    public string MaterialName { get; set; } = "";
    public string UnitAbbreviation { get; set; } = "";
    public List<AiTransactionPoint> History { get; set; } = new();
}

public class AiAnomalyItem
{
    public string AnomalyType { get; set; } = "";
    public string Severity { get; set; } = "";
    public double Score { get; set; }
    public string? Date { get; set; }
    public string Explanation { get; set; } = "";
    public string? ReferenceTransactionType { get; set; }
}

public class AiAnomalyResponse
{
    public string MaterialId { get; set; } = "";
    public string MaterialCode { get; set; } = "";
    public string UnitAbbreviation { get; set; } = "";
    public int AnomalyCount { get; set; }
    public List<AiAnomalyItem> Anomalies { get; set; } = new();
    public string OverallRisk { get; set; } = "";
    public string AdvisoryNote { get; set; } = "";
}

// ─── Request Hint ─────────────────────────────────────────────────────────────

/// <summary>
/// Client request DTO for request hint. Accepts ONLY RequestId.
/// All material, quantity, and request type details are derived server-side from the database.
/// </summary>
public class AiRequestHintInputDto
{
    public Guid RequestId { get; set; }
}

public class AiRequestHintRequest
{
    public string MaterialId { get; set; } = "";
    public string MaterialCode { get; set; } = "";
    public string MaterialName { get; set; } = "";
    public string UnitAbbreviation { get; set; } = "";
    public string RequestType { get; set; } = "";
    public double RequestedQuantity { get; set; }
    public double CurrentStock { get; set; }
    public double MinimumStock { get; set; }
    public double? MaximumStock { get; set; }
    [JsonPropertyName("avg_daily_out_30d")]
    public double AvgDailyOut30d { get; set; }
    public double PendingInQuantity { get; set; }
    public double PendingOutQuantity { get; set; }
}

public class AiRequestHintResponse
{
    public string MaterialId { get; set; } = "";
    public string HintLevel { get; set; } = "";
    public string Hint { get; set; } = "";
    public string AdvisoryNote { get; set; } = "";
}

// ─── Unavailable fallbacks ────────────────────────────────────────────────────

public static class AiFallbacks
{
    public static AiStatusDto Unavailable() => new()
    {
        Status = "unavailable",
        Version = "-",
        ModelsLoaded = false,
        Capabilities = new(),
        IsAvailable = false,
    };

    public static AiForecastResponse ForecastUnavailable(string materialId, string materialCode, string unit) => new()
    {
        MaterialId = materialId,
        MaterialCode = materialCode,
        UnitAbbreviation = unit,
        ForecastDays = 0,
        ModelVersion = "N/A",
        Confidence = 0,
        AvgDailyOut = 0,
        AvgDailyIn = 0,
        EstimatedDaysUntilStockout = null,
        Points = new(),
        AdvisoryNote = "Advisory: AI service is currently unavailable. Forecast data cannot be displayed.",
    };

    public static AiReorderSuggestionsResponse SuggestionsUnavailable() => new()
    {
        GeneratedAt = DateTime.UtcNow.ToString("O"),
        SuggestionCount = 0,
        Suggestions = new(),
        AdvisoryNote = "Advisory: AI service is currently unavailable. Reorder suggestions cannot be displayed.",
    };

    public static AiAnomalyResponse AnomaliesUnavailable(string materialId, string materialCode, string unit) => new()
    {
        MaterialId = materialId,
        MaterialCode = materialCode,
        UnitAbbreviation = unit,
        AnomalyCount = 0,
        Anomalies = new(),
        OverallRisk = "UNKNOWN",
        AdvisoryNote = "Advisory: AI service is currently unavailable. Anomaly data cannot be displayed.",
    };

    public static AiRequestHintResponse HintUnavailable(string materialId) => new()
    {
        MaterialId = materialId,
        HintLevel = "INFO",
        Hint = "Advisory: AI service is currently unavailable. No advisory hint available.",
        AdvisoryNote = "Advisory: AI advisory service is offline.",
    };
}
