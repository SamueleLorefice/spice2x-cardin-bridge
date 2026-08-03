namespace Spice2x.Api.Models;

/// <summary>A named value state as returned by <c>analogs.read</c>/<c>buttons.read</c>/<c>lights.read</c>.</summary>
/// <remarks>
/// The API returns entries as <c>{"name": ..., "state": ..., "active": bool}</c>.
/// </remarks>
public readonly record struct InputState(string Name, double Value, bool Active);

/// <summary>A touch point as returned by <c>touch.read</c>.</summary>
public readonly record struct TouchPoint(int Id, int X, int Y);