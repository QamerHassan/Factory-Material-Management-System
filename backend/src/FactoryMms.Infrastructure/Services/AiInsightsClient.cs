using System;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using FactoryMms.Application.DTOs.Ai;
using FactoryMms.Application.Interfaces;
using Microsoft.Extensions.Logging;

namespace FactoryMms.Infrastructure.Services;

/// <summary>
/// HTTP client implementation of IAiInsightsClient.
/// Calls the internal FastAPI AI service.
///
/// Guarantees:
/// - NEVER modifies inventory or business entities.
/// - Timeouts are enforced (default 8 seconds per request).
/// - ALL failures are caught and return a graceful advisory fallback.
/// - The browser never calls this directly — it goes: Frontend → .NET → FastAPI.
/// </summary>
public sealed class AiInsightsClient : IAiInsightsClient
{
    private readonly HttpClient _http;
    private readonly ILogger<AiInsightsClient> _log;

    private static readonly JsonSerializerOptions _json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        PropertyNameCaseInsensitive = true,
    };

    public AiInsightsClient(HttpClient http, ILogger<AiInsightsClient> log)
    {
        _http = http;
        _log = log;
    }

    // ─── Status ───────────────────────────────────────────────────────────────

    public async Task<AiStatusDto> GetStatusAsync(CancellationToken ct = default)
    {
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(5));

            var resp = await _http.GetAsync("/ai/status", cts.Token);
            resp.EnsureSuccessStatusCode();
            var result = await resp.Content.ReadFromJsonAsync<AiStatusDto>(_json, cts.Token)
                         ?? AiFallbacks.Unavailable();
            result.IsAvailable = true;
            return result;
        }
        catch (Exception ex)
        {
            _log.LogWarning("AI service status check failed: {Msg}", ex.Message);
            return AiFallbacks.Unavailable();
        }
    }

    // ─── Forecast ─────────────────────────────────────────────────────────────

    public async Task<AiForecastResponse> GetForecastAsync(AiForecastRequest request, CancellationToken ct = default)
    {
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(8));

            var resp = await _http.PostAsJsonAsync("/ai/forecast", request, _json, cts.Token);
            resp.EnsureSuccessStatusCode();
            return await resp.Content.ReadFromJsonAsync<AiForecastResponse>(_json, cts.Token)
                   ?? AiFallbacks.ForecastUnavailable(request.MaterialId, request.MaterialCode, request.UnitAbbreviation);
        }
        catch (Exception ex)
        {
            _log.LogWarning("AI forecast failed for material {Code}: {Msg}", request.MaterialCode, ex.Message);
            return AiFallbacks.ForecastUnavailable(request.MaterialId, request.MaterialCode, request.UnitAbbreviation);
        }
    }

    // ─── Reorder Suggestions ──────────────────────────────────────────────────

    public async Task<AiReorderSuggestionsResponse> GetReorderSuggestionsAsync(AiReorderSuggestionsRequest request, CancellationToken ct = default)
    {
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(8));

            var resp = await _http.PostAsJsonAsync("/ai/reorder-suggestions", request, _json, cts.Token);
            resp.EnsureSuccessStatusCode();
            return await resp.Content.ReadFromJsonAsync<AiReorderSuggestionsResponse>(_json, cts.Token)
                   ?? AiFallbacks.SuggestionsUnavailable();
        }
        catch (Exception ex)
        {
            _log.LogWarning("AI reorder suggestions failed: {Msg}", ex.Message);
            return AiFallbacks.SuggestionsUnavailable();
        }
    }

    // ─── Anomalies ────────────────────────────────────────────────────────────

    public async Task<AiAnomalyResponse> GetAnomaliesAsync(AiAnomalyCheckRequest request, CancellationToken ct = default)
    {
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(8));

            var resp = await _http.PostAsJsonAsync("/ai/anomalies", request, _json, cts.Token);
            resp.EnsureSuccessStatusCode();
            return await resp.Content.ReadFromJsonAsync<AiAnomalyResponse>(_json, cts.Token)
                   ?? AiFallbacks.AnomaliesUnavailable(request.MaterialId, request.MaterialCode, request.UnitAbbreviation);
        }
        catch (Exception ex)
        {
            _log.LogWarning("AI anomaly detection failed for material {Code}: {Msg}", request.MaterialCode, ex.Message);
            return AiFallbacks.AnomaliesUnavailable(request.MaterialId, request.MaterialCode, request.UnitAbbreviation);
        }
    }

    // ─── Request Hint ─────────────────────────────────────────────────────────

    public async Task<AiRequestHintResponse> GetRequestHintAsync(AiRequestHintRequest request, CancellationToken ct = default)
    {
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(5));

            var resp = await _http.PostAsJsonAsync("/ai/request-hint", request, _json, cts.Token);
            resp.EnsureSuccessStatusCode();
            return await resp.Content.ReadFromJsonAsync<AiRequestHintResponse>(_json, cts.Token)
                   ?? AiFallbacks.HintUnavailable(request.MaterialId);
        }
        catch (Exception ex)
        {
            _log.LogWarning("AI request hint failed for material {Code}: {Msg}", request.MaterialCode, ex.Message);
            return AiFallbacks.HintUnavailable(request.MaterialId);
        }
    }
}
