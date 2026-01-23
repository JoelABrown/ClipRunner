namespace Mooseware.ClipRunner;

/// <summary>
/// Web API Message Container
/// </summary>
public enum ApiMessageVerb
{
    /// <summary>
    /// No API message defined (yet)
    /// </summary>
    None = 0,
    /// <summary>
    /// Transport controls (e.g. play|stop)
    /// Note that PLAY also returns track duration information to support a countdown
    /// </summary>
    Transport,
    /// <summary>
    /// Track selection controls (e.g. previous|next|first)
    /// </summary>
    Playlist,
    /// <summary>
    /// What to do when the current clip finishes (e.g. take1pvw2|take2pvw1|takemp1pvw1|takemp2pvw1|runnext|noaction)
    /// </summary>
    WhenDone,
    /// <summary>
    /// Viewer window display actions (e.g. hideidle|showidle)
    /// </summary>
    Viewer,
    /// <summary>
    /// Retrieve status information (GET) (See StatusApiViewModel.cs)
    /// </summary>
    Status
}

/// <summary>
/// An API message from a remote controlling app
/// </summary>
public class ApiMessage
{
    /// <summary>
    /// The action type of the message
    /// </summary>
    public ApiMessageVerb Verb { get; set; } = ApiMessageVerb.None;
    /// <summary>
    /// Particular details of what has been requested within the context of the type of message
    /// </summary>
    public string Parameters { get; set; } = string.Empty;

    // String constants that define the acceptable query parameters for the various verbs
    // ----------------------------------------------------------------------------------

    public const string TransportPlay = "play";
    public const string TransportStop = "stop";
    public const string PlaylistPrevious = "previous";
    public const string PlaylistNext = "next";
    public const string PlaylistFirst = "first";
    public const string WhenDoneTake1Pvw2 = "take1pvw2";
    public const string WhenDoneTake2Pvw1 = "take2pvw1";
    public const string WhenDoneTakeMp1Pvw1 = "takemp1pvw1";
    public const string WhenDoneTakeMp2Pvw1 = "takemp2pvw1";
    public const string WhenDoneRunNext = "runnext";
    public const string WhenDoneNoAction = "noaction";
    public const string ViewerHideIdle = "hideidle";
    public const string ViewerShowIdle = "showidle";
}