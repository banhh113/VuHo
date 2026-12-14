using CLBVo.Data;
using CLBVo.Models;

namespace CLBVo.Services;

/// <summary>
/// Ghi AiAuditLog (chỉ metadata, không PII) cho mỗi lượt hỏi AI.
/// Best-effort: lỗi ghi log không bao giờ được làm hỏng câu trả lời.
/// </summary>
public sealed class AiAuditLogService
{
    private readonly AppDbContext _db;
    private readonly ILogger<AiAuditLogService> _logger;

    public AiAuditLogService(AppDbContext db, ILogger<AiAuditLogService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task LogAsync(
        AiScope scope,
        string intent,
        string toolName,
        int recordCount,
        bool geminiCalled,
        bool success,
        string? errorType,
        int latencyMs,
        CancellationToken cancellationToken = default)
    {
        try
        {
            _db.AiAuditLogs.Add(new AiAuditLog
            {
                Scope = scope.ToString().ToLowerInvariant(),
                Intent = Truncate(intent, 80),
                ToolName = Truncate(toolName, 120),
                RecordCount = recordCount,
                GeminiCalled = geminiCalled,
                Success = success,
                ErrorType = string.IsNullOrWhiteSpace(errorType)
                    ? null
                    : (errorType.Length > 120 ? errorType[..120] : errorType),
                LatencyMs = Math.Max(0, latencyMs),
                CreatedAt = Helpers.TimeHelper.NowVN()
            });
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Không ghi nội dung nhạy cảm; chỉ loại lỗi.
            _logger.LogWarning(ex, "Failed to write AiAuditLog for scope {Scope}, intent {Intent}.", scope, intent);
        }
    }

    private static string Truncate(string? value, int max)
    {
        var v = value ?? "";
        return v.Length > max ? v[..max] : v;
    }
}
