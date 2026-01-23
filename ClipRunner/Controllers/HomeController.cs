using Microsoft.AspNetCore.Mvc;
using System.Collections.Concurrent;
using System.Text.Json;
using Mooseware.ClipRunner.ViewModels;

namespace Mooseware.ClipRunner.Controllers;

/// <summary>
/// Controller for HTTP APIs for Cantor In A Box
/// </summary>
public class HomeController : Controller
{
    /// <summary>
    /// Message queue to pass requests received by this controller to the UI thread for handling
    /// </summary>
    private readonly ConcurrentQueue<ApiMessage> _messageQueue;

    public HomeController(ConcurrentQueue<ApiMessage> msgQueue)
    {
        _messageQueue = msgQueue;
    }

    /// <summary>
    /// Status retrieval API. Gets key current status information recorded by the UI thread in a shared temporary file
    /// </summary>
    /// <returns>StatusApiViewModel details in JSON format</returns>
    [HttpGet("/status")]
    public ActionResult<StatusApiViewModel> Status()
    {
        // Read the status transfer file and return the contents as JSON.
        StatusApiViewModel status = ReadStatusApiDetailsFile();
        return Ok(status);
    }

    /// <summary>
    /// Full path and file spec of the temporary file used to transfer status information from the UI thread to the API thread
    /// </summary>
    private string _statusApiDetailsFilespec = string.Empty;

    /// <summary>
    /// The Mutex name to use for the status file. DWR: this must also be set in MainWindow.xaml.cs to an identical value!
    /// </summary>
    private const string _statusApiFilespecMutex = "ClipRunnerStatusFile";

    /// <summary>
    /// Retrieve the details from the temporary status transmission file
    /// </summary>
    /// <returns>The status information in a POCO</returns>
    internal StatusApiViewModel ReadStatusApiDetailsFile()
    {
        StatusApiViewModel result = new();
        if (String.IsNullOrEmpty(_statusApiDetailsFilespec))
        {
            // Set the API details transfer file name DWR: this must be the same as in MainWindow.xaml.cs
            _statusApiDetailsFilespec = System.IO.Path.GetTempPath() + "ClipRunnerStatusAPI.json";
        }
        if (System.IO.File.Exists(_statusApiDetailsFilespec))
        {
            using var mutex = new Mutex(false, _statusApiFilespecMutex);
            var hasHandle = false;
            try
            {
                hasHandle = mutex.WaitOne(Timeout.Infinite, false);
                string content = System.IO.File.ReadAllText(_statusApiDetailsFilespec);
                var statusContent = JsonSerializer.Deserialize<StatusApiViewModel>(content);
                if (statusContent is not null)
                {
                    result = statusContent;
                }
            }
            catch (Exception)
            {
                throw;
            }
            finally
            {
                if (hasHandle)
                {
                    mutex.ReleaseMutex();
                }
            }
        }
        return result;
    }

    /// <summary>
    /// HTTP API controller for transport actions (play|stop)
    /// </summary>
    /// <param name="cmd">A string indicating the type of action being requested</param>
    /// <returns>HTTP response code (200 if OK)</returns>
    [Route("/transport")]
    [HttpPost()]
    public IActionResult Transport(string cmd="?")
    {
        // Verify that the command is acceptable
        string command = cmd.ToLower().Trim();
        if (command == ApiMessage.TransportPlay 
         || command == ApiMessage.TransportStop)
        {
            ApiMessage message = new()
            {
                Verb = ApiMessageVerb.Transport,
                Parameters = cmd
            };
            _messageQueue.Enqueue(message);

            // When playing, return key status information
            if (command == ApiMessage.TransportPlay)
            {
                StatusApiViewModel statusVm = ReadStatusApiDetailsFile();
                TransportPlayApiViewModel playVm = new()
                {
                    CanPlay = statusVm.CanPlay,
                    CanStop = statusVm.CanStop,
                    ClipHours = statusVm.ClipHours,
                    ClipMinutes = statusVm.ClipMinutes,
                    ClipSeconds = statusVm.ClipSeconds
                };
                return Ok(playVm);
            }
            else
            {
                return Ok();
            }
        }
        else
        {
            return BadRequest();
        }
    }

    /// <summary>
    /// HTTP API controller for playlist action (next track|previous track|from the top)
    /// </summary>
    /// <param name="cmd">A string indicating the type of action being requested</param>
    /// <returns>HTTP response code (200 if OK)</returns>
    [Route("/playlist")]
    [HttpPost()]
    public IActionResult Playlist(string cmd = "?")
    {
        // Verify that the command is acceptable
        string command = cmd.ToLower().Trim();
        if (command == ApiMessage.PlaylistPrevious 
         || command == ApiMessage.PlaylistNext
         || command == ApiMessage.PlaylistFirst)
        {
            ApiMessage message = new()
            {
                Verb = ApiMessageVerb.Playlist,
                Parameters = cmd
            };
            _messageQueue.Enqueue(message);
            return Ok();
        }
        else
        {
            return BadRequest();
        }
    }

    /// <summary>
    /// HTTP API controller for what to do when the current clip finishes
    /// (e.g. take1pvw2|take2pvw1|takemp1pvw1|takemp2pvw1|runnext|noaction)
    /// </summary>
    /// <param name="cmd">A string indicating the type of action being requested</param>
    /// <returns>HTTP response code (200 if OK)</returns>
    [Route("/whendone")]
    [HttpPost()]
    public IActionResult Volume(string cmd = "?")
    {
        // Verify that the command is acceptable
        string command = cmd.ToLower().Trim();
        if (command == ApiMessage.WhenDoneTake1Pvw2
         || command == ApiMessage.WhenDoneTake2Pvw1
         || command == ApiMessage.WhenDoneTakeMp1Pvw1
         || command == ApiMessage.WhenDoneTakeMp2Pvw1
         || command == ApiMessage.WhenDoneRunNext
         || command == ApiMessage.WhenDoneNoAction)
        {
            ApiMessage message = new()
            {
                Verb = ApiMessageVerb.WhenDone,
                Parameters = cmd
            };
            _messageQueue.Enqueue(message);
            return Ok();
        }
        else
        {
            return BadRequest();
        }
    }

    /// <summary>
    /// HTTP API controller for viewer window display actions (e.g. hideidle|showidle)
    /// </summary>
    /// <param name="cmd">A string indicating the type of action being requested</param>
    /// <returns>HTTP response code (200 if OK)</returns>
    [Route("/viewer")]
    [HttpPost()]
    public IActionResult Viewer(string cmd = "?")
    {
        // Verify that the command is acceptable
        string command = cmd.ToLower().Trim();
        if (command == ApiMessage.ViewerHideIdle
         || command == ApiMessage.ViewerShowIdle)
        {
            ApiMessage message = new()
            {
                Verb = ApiMessageVerb.Viewer,
                Parameters = cmd
            };
            _messageQueue.Enqueue(message);
            return Ok();
        }
        else
        {
            return BadRequest();
        }
    }
}
