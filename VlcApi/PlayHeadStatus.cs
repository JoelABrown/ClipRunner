using System;
using System.Collections.Generic;
using System.Text;
using System.Xml.Serialization;

namespace Mooseware.ClipRunner.VlcApi
{
    [XmlRoot("root")]
    public class PlayHeadStatus
    {
        public enum Status
        {
            Undetermined,
            Paused,
            Playing,
            Stopped
        }
        [XmlElement("fullscreen")]
        public bool FullScreen { get; set; }

        [XmlElement("currentplid")]
        public int CurrentPlaylistID { get; set; }

        [XmlElement("time")]
        public int Position { get; set; }

        [XmlElement("length")]
        public int Length { get; set; }

        [XmlElement("state")]
        public string State { get; set; }

        [XmlIgnore]
        public int Remaining
        {
            get
            {
                return Length - Position;
            }
        }
        [XmlIgnore]
        public Status StatusCode
        {
            get
            {
                Status result = Status.Undetermined;
                switch (State)
                {
                    case "paused":
                        result = Status.Paused;
                        break;
                    case "playing":
                        result = Status.Playing;
                        break;
                    case "stopped":
                        result = Status.Stopped;
                        break;
                    default:
                        break;
                }
                return result;
            }
        }
        public PlayHeadStatus()
        {
            FullScreen = false;
            CurrentPlaylistID = -1;
            Position = 0;
            Length = 0;
            State = string.Empty;
        }
    }
}
