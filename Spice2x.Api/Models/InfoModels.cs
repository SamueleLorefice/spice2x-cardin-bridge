using System.Text.Json.Serialization;

namespace Spice2x.Api.Models;

/// <summary>Result of <c>info.avs</c>.</summary>
public sealed class AvsInfo
{
    [JsonPropertyName("model")] public string Model { get; set; } = "";
    [JsonPropertyName("dest")] public string Destination { get; set; } = "";
    [JsonPropertyName("spec")] public string Specification { get; set; } = "";
    [JsonPropertyName("rev")] public string Revision { get; set; } = "";
    [JsonPropertyName("ext")] public string Extension { get; set; } = "";
}

/// <summary>Result of <c>info.launcher</c>.</summary>
public sealed class LauncherInfo
{
    [JsonPropertyName("version")] public string Version { get; set; } = "";
    [JsonPropertyName("compile_date")] public string CompileDate { get; set; } = "";
    [JsonPropertyName("compile_time")] public string CompileTime { get; set; } = "";
    [JsonPropertyName("system_time")] public string SystemTime { get; set; } = "";
    [JsonPropertyName("args")] public string[] Args { get; set; } = Array.Empty<string>();
}

/// <summary>Result of <c>info.memory</c>.</summary>
public sealed class MemoryInfo
{
    public ulong TotalVirtual { get; set; }
    public ulong UsedVirtual { get; set; }
    public ulong BytesVirtual { get; set; }
    public ulong TotalPhysical { get; set; }
    public ulong UsedPhysical { get; set; }
    public ulong BytesPhysical { get; set; }
}