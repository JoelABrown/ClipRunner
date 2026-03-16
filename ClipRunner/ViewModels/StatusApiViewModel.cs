namespace Mooseware.ClipRunner.ViewModels;

/// <summary>
/// The information returned (in JSON format) when the Status API is called
/// </summary>
public class StatusApiViewModel
{
    /// <summary>
    /// Transport state (CUED|PLAYING|EMPTY)
    /// </summary>
    public string Transport { get; set; } = "(Empty)";

    /// <summary>
    /// Playlist clip position (n of m|None)
    /// </summary>
    public string Playlist { get; set; } = "No Clip";

    /// <summary>
    /// Whether or not the Next playlist button is enabled
    /// </summary>
    public bool CanNext { get; set; } = false;

    /// <summary>
    /// Whether or not the Previous playlist button is enabled
    /// </summary>
    public bool CanPrevious { get; set; } = false;

    /// <summary>
    /// Whether or not the Play transport button is enabled
    /// </summary>
    public bool CanPlay { get; set; } = false;

    /// <summary>
    /// Whether or not the Stop transport button is enabled
    /// </summary>
    public bool CanStop { get; set; } = false;

    /// <summary>
    /// Encoded string indicating what to do when the current clip finishes playing
    /// </summary>
    public string WhenDone { get; set; } = string.Empty;

    /// <summary>
    /// Is automatically hiding the Viewer Window when it's idle (or not)
    /// </summary>
    public bool IsAutoHiding { get; set; } = false;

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

    /// <summary>
    /// Creates a new StatusApiViewModel
    /// </summary>
    public StatusApiViewModel()
    {

    }
}
