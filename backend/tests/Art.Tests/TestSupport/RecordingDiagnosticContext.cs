using Serilog;

namespace Art.Tests.TestSupport;

/// <summary>
/// 记录写入 DiagnosticContext 的属性
/// </summary>
public sealed class RecordingDiagnosticContext : IDiagnosticContext
{
    public Dictionary<string, object?> Properties { get; } = new();

    public void Set(string propertyName, object? value, bool destructureObjects = false) => Properties[propertyName] = value;

    public void SetException(Exception exception)
    {
    }

    public string? Get(string propertyName) => Properties.TryGetValue(propertyName, out var value) ? value?.ToString() : null;
}
