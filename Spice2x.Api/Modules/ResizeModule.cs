using System.Text.Json;

namespace Spice2x.Api.Modules;

/// <summary><c>resize</c> module — configure the image resize hook.</summary>
public sealed class ResizeModule : ModuleBase
{
    internal ResizeModule(SpiceClient client) : base(client) { }

    /// <summary>Enables or disables the image resize state.</summary>
    public async Task SetEnabledAsync(bool enabled, CancellationToken ct = default)
    {
        await Client.CallAsync("resize", "image_resize_enable", new object?[] { enabled }, ct);
    }

    /// <summary>Sets the active resize scene. Pass 0 to disable resizing.</summary>
    public async Task SetSceneAsync(int scene, CancellationToken ct = default)
    {
        await Client.CallAsync("resize", "image_resize_set_scene", new object?[] { scene }, ct);
    }
}