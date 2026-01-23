namespace Mooseware.ClipRunner.Configuration;

/// <summary>
/// Application configuration settings (read-only at application start) for configuring the application
/// The settings are loaded from appsettings.json in a section called "ApplicationSettings".
/// </summary>
public class AppSettings
{
    /// <summary>
    /// The base of the URL for the HTTP Web API
    /// </summary>
    public string WebApiUrlRoot { get; set; } = "0.0.0.0";
    /// <summary>
    /// The port number of the URL for the HTTP Web API
    /// </summary>
    public string WebApiUrlPort { get; set; } = "80";
}
