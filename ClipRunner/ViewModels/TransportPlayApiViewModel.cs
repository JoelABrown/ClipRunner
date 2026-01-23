namespace Mooseware.ClipRunner.ViewModels;

/// <summary>
/// The information returned (in JSON format) when the Transport Play API is called
/// </summary>
public class TransportPlayApiViewModel
{
    /// <summary>
    /// Whether or not the Play transport button is enabled
    /// </summary>
    public bool CanPlay { get; set; } = false;

    /// <summary>
    /// Whether or not the Stop transport button is enabled
    /// </summary>
    public bool CanStop { get; set; } = false;
    /// <summary>
    /// Whole number of hours in the current playlist clip
    /// </summary>
    public int ClipHours { get; set; } = 0;

    /// <summary>
    /// Whole number of minutes in the current playlist clip
    /// </summary>
    public int ClipMinutes { get; set; } = 0;

    /// <summary>
    /// Whole number of seconds in the current playlist clip
    /// </summary>
    public int ClipSeconds { get; set; } = 0;
}
