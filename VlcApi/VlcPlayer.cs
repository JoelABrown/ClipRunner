using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Runtime.ExceptionServices;
using System.Runtime.Serialization.Formatters;
using System.Text;
using System.Threading.Tasks;
using System.Web;
using System.Xml;

namespace Mooseware.ClipRunner.VlcApi
{
    // If in doubt, look here: https://wiki.videolan.org/VLC_HTTP_requests/

    public class VlcPlayer
    {
        private readonly HttpClient _httpClient;
        public Uri EndPointRoot { get; private set; }
        public ConnectionStatus Connection { get; private set; }
        public PlayHeadStatus LatestPlayHeadStatus { get; private set; }
        public Dictionary<int, Track> Playlist { get; private set; }
        private readonly List<int> playlistKeysInOrder;

        public enum ConnectionStatus
        {
            NotTested,
            Passed,
            Failed
        }

        public string DebugMessage { get; set; }

        private readonly string _xmlHeader = "<?xml version=\"1.0\" encoding=\"utf-8\" standalone=\"yes\" ?>";

        public VlcPlayer(Uri endPointBase, string vlcPlayerCredentials)
        {
            Connection = ConnectionStatus.NotTested;

            // Make sure we got an endpoint URI...
            if (endPointBase == null)
            {
                throw new ArgumentNullException("endPointBase");
            }
            // Build up the base endpoint to include the "middle" of the API URI...
            EndPointRoot = new Uri(endPointBase, "/requests/");

            // Configure the VLC HTTP client for using GET calls...
            _httpClient = new HttpClient();
            var creds = Encoding.ASCII.GetBytes(":" + vlcPlayerCredentials);
            _httpClient.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Basic", Convert.ToBase64String(creds));
            _httpClient.DefaultRequestHeaders.Accept.Add(new System.Net.Http.Headers.MediaTypeWithQualityHeaderValue("application/xml"));

            LatestPlayHeadStatus = new PlayHeadStatus();
            Playlist = new Dictionary<int, Track>();
            playlistKeysInOrder = new List<int>();
        }

        public async Task<ConnectionStatus> TestConnection()
        {
            // Simple get status call establishes connection validity...
            var requestUri = CreateRequestUri("status.xml");
            var resultBody = await GetAsync(requestUri);

            DebugMessage = resultBody;

            // If we got an XML file back then we know that there's a valid connection.
            if (resultBody.Length >= _xmlHeader.Length
                && resultBody.Substring(0, _xmlHeader.Length) == _xmlHeader)
            {
                Connection = ConnectionStatus.Passed;
            }
            else
            {
                Connection = ConnectionStatus.Failed;
            }

            return Connection;
        }

        public async Task<PlayHeadStatus> CheckPlayHeadStatus()
        {
            var requestUri = CreateRequestUri("status.xml");
            var resultBody = await GetAsync(requestUri);

            DebugMessage = resultBody;

            // Deserialize the message into the component parts of interest...
            LatestPlayHeadStatus = resultBody.XmlDeserializeFromString<PlayHeadStatus>();

            return LatestPlayHeadStatus;
        }

        public async Task<int> ReadPlaylist()
        {
            Playlist.Clear();
            playlistKeysInOrder.Clear();

            // Simple get status call establishes connection validity...
            var requestUri = CreateRequestUri("playlist.xml");
            var resultBody = await GetAsync(requestUri);

            DebugMessage = resultBody;

            // Parse the response into playlist items (Tracks)...
            using StringReader str = new StringReader(resultBody);
            using XmlReader xml = XmlReader.Create(str);
            while (xml.Read())
            {
                switch (xml.NodeType)
                {
                    case XmlNodeType.Element:
                        if (xml.Name == "leaf")
                        {
                            int id = int.TryParse(xml.GetAttribute("id"), out int trackId) ? trackId : 0;
                            Playlist.Add(id, new Track()
                            {
                                ID = id,
                                Name = xml.GetAttribute("name") ?? "{null}",
                                Duration = int.TryParse(xml.GetAttribute("duration"), out int trackDuration) ? trackDuration : 0,
                                Location = xml.GetAttribute("uri") ?? "{null}"
                            });
                            playlistKeysInOrder.Add(id);
                        }
                        break;
                    default:
                        break;
                }
            }

            return Playlist.Count;
        }

        public async Task<bool> PlayTrack(int trackId)
        {
            // Is this a track we know?
            if (Playlist.ContainsKey(trackId))
            {
                var requestUri = CreateRequestUri("status.xml", "?command=pl_play&id=" + trackId.ToString());
                var resultBody = await GetAsync(requestUri);

                DebugMessage = resultBody;

                // Deserialize the message into the component parts of interest...
                LatestPlayHeadStatus = resultBody.XmlDeserializeFromString<PlayHeadStatus>();
            }

            return Playlist.ContainsKey(trackId);
        }

        public async Task<bool> StopPlayback()
        {
            bool result = false;

            var requestUri = CreateRequestUri("status.xml", "?command=pl_stop");
            var resultBody = await GetAsync(requestUri);

            DebugMessage = resultBody;

            // Deserialize the message into the component parts of interest...
            LatestPlayHeadStatus = resultBody.XmlDeserializeFromString<PlayHeadStatus>();

            return result;
        }

        public async Task<bool> CueUpTrack(int trackId)
        {
            // Is this a track we know?
            if (Playlist.ContainsKey(trackId))
            {
                var request1Uri = CreateRequestUri("status.xml", "?command=pl_stop");
                var request2Uri = CreateRequestUri("status.xml", "?command=pl_volume&val=0%");
                var request3Uri = CreateRequestUri("status.xml", "?command=pl_play&id=" + trackId.ToString());
                var request4Uri = CreateRequestUri("status.xml", "?command=pl_pause");
                var request5Uri = CreateRequestUri("status.xml", "?command=pl_seek&val=1");     // 0 Seconds isn't reliable.
                var request6Uri = CreateRequestUri("status.xml", "?command=pl_volume&val=100%");

                _ = await GetAsync(request1Uri);
                _ = await GetAsync(request2Uri);
                _ = await GetAsync(request3Uri);
                _ = await GetAsync(request4Uri);
                _ = await GetAsync(request5Uri);
                var resultBody = await GetAsync(request6Uri);

                DebugMessage = resultBody;

                // Deserialize the message into the component parts of interest...
                LatestPlayHeadStatus = resultBody.XmlDeserializeFromString<PlayHeadStatus>();
            }

            return Playlist.ContainsKey(trackId);
        }

        public async Task<int> LoadPlaylist(string[] videoFileNames)
        {
            int result = 0;
            // Clear the current playlist (if any)...
            await ClearPlaylist();

            // Then load the playlist with the given file names...
            foreach (var fileName in videoFileNames)
            {
                // Simple get status call establishes connection validity...
                string filespec = HttpUtility.UrlEncode(fileName);
                var requestUri = CreateRequestUri("status.xml", "?command=in_enqueue&input=" + filespec);
                var resultBody = await GetAsync(requestUri);

                // Add one to the number of files added to the play list...
                result++;
            }

            await ReadPlaylist();

            return result;
        }

        public async Task<bool> ClearPlaylist()
        {
            bool result = false;

            Playlist.Clear();

            // Simple get status call establishes connection validity...
            var requestUri = CreateRequestUri("status.xml", "?command=pl_empty");
            var resultBody = await GetAsync(requestUri);

            DebugMessage = resultBody;

            // Deserialize the message into the component parts of interest...
            LatestPlayHeadStatus = resultBody.XmlDeserializeFromString<PlayHeadStatus>();

            return result;
        }

        private Uri CreateRequestUri(string relativePath, string queryString = "")
        {
            var endpoint = new Uri(EndPointRoot, relativePath);
            var uriBuilder = new UriBuilder(endpoint)
            {
                Query = queryString
            };
            return uriBuilder.Uri;
        }

        private async Task<string> GetAsync(Uri requestUrl)
        {
            ExceptionDispatchInfo capturedException = null;
            string result = string.Empty;

            try
            {
                Task<string> response = _httpClient.GetStringAsync(requestUrl);

                string gar = await response;

                result = gar;
            }
            catch (Exception ex)
            {
                capturedException = ExceptionDispatchInfo.Capture(ex);
            }

            if (capturedException != null)
            {
                return "No Connection.";
            }

            return result;
        }

        public Track GetTrackBySequence(int sequence)
        {
            Track result = null;

            if (sequence >= 0 && sequence < playlistKeysInOrder.Count)
            {
                result = Playlist[playlistKeysInOrder[sequence]];
            }
            return result;
        }

        public int TrackIdBySequence(int sequence)
        {
            if (sequence >= 0 && sequence < playlistKeysInOrder.Count)
            {
                return playlistKeysInOrder[sequence];
            }
            else
            {
                return 0;
            }
        }

        public int TrackSequenceById(int id)
        {
            int result = 0;
            for (int i = 0; i < playlistKeysInOrder.Count; i++)
            {
                if (playlistKeysInOrder[i]==id)
                {
                    result = i;
                    break;
                }
            }
            return result;
        }
    }

    
}
