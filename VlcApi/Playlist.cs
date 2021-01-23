using System;
using System.Collections.Generic;
using System.Text;

namespace Mooseware.ClipRunner.VlcApi
{
    public class Playlist
    {
        public Dictionary<int,Track> Tracks { get; private set; }

        public Playlist()
        {
            Tracks = new Dictionary<int,Track>();
        }
    }
}
