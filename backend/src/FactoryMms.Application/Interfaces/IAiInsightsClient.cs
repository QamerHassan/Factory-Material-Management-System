using System.Threading;
using System.Threading.Tasks;
using FactoryMms.Application.DTOs.Ai;

namespace FactoryMms.Application.Interfaces;

/// <summary>
/// Advisory AI insights client.
///
/// Contract:
/// - NEVER modifies inventory_stock or inventory_transactions.
/// - NEVER approves, rejects, or confirms any business transaction.
/// - All methods return advisory data wrapped in a degraded fallback when the AI service is unavailable.
/// - The browser NEVER calls this — only the .NET backend calls this interface.
/// - Every result from this client must be clearly labelled "advisory" in the API response.
/// </summary>
public interface IAiInsightsClient
{
    /// <summary>
    /// Check whether the AI service is online and healthy.
    /// </summary>
    Task<AiStatusDto> GetStatusAsync(CancellationToken ct = default);

    /// <summary>
    /// Request a demand forecast for a single material.
    /// Returns a graceful fallback if the service is down.
    /// </summary>
    Task<AiForecastResponse> GetForecastAsync(AiForecastRequest request, CancellationToken ct = default);

    /// <summary>
    /// Get reorder suggestions for a list of materials.
    /// Returns an empty fallback if the service is down.
    /// </summary>
    Task<AiReorderSuggestionsResponse> GetReorderSuggestionsAsync(AiReorderSuggestionsRequest request, CancellationToken ct = default);

    /// <summary>
    /// Detect anomalies in a single material's transaction history.
    /// Returns a graceful fallback if the service is down.
    /// </summary>
    Task<AiAnomalyResponse> GetAnomaliesAsync(AiAnomalyCheckRequest request, CancellationToken ct = default);

    /// <summary>
    /// Get a real-time advisory hint for a pending request.
    /// Returns a graceful fallback if the service is down.
    /// </summary>
    Task<AiRequestHintResponse> GetRequestHintAsync(AiRequestHintRequest request, CancellationToken ct = default);
}
