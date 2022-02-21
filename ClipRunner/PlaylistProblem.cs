using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.IO;

namespace Mooseware.ClipRunner
{
    /// <summary>
    /// Pointer to a track that has a problem
    /// </summary>
    public class PlaylistProblem
    {
        /// <summary>
        /// Index of the track in the playlist
        /// </summary>
        public int TrackSequence { get; set; }
        /// <summary>
        /// Full path and file name of the file
        /// </summary>
        public string Filespec { get; set; }
        /// <summary>
        /// Problem with the file
        /// </summary>
        public string Problem { get; set; }
        /// <summary>
        /// File name (without the path)
        /// </summary>
        public string Filename
        {
            get
            {
                return Path.GetFileName(Filespec);
            }
        }

        public PlaylistProblem()
        {

        }

        public PlaylistProblem(int sequence, string fileSpec, string problem)
        {
            this.TrackSequence = sequence;
            this.Filespec = fileSpec;
            this.Problem = problem;
        }
    }
}
