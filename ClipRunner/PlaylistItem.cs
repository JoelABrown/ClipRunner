using System;
using System.Collections.Generic;
using System.IO;

namespace Mooseware.ClipRunner
{
    /// <summary>
    /// A single item in the playlist
    /// </summary>
    [Serializable]
    public class PlaylistItem
    {
        /// <summary>
        /// How to handle running a clip
        /// </summary>
        public enum RunAction
        {
            /// <summary>
            /// Do the usual things (start the clip, switch to the clip on the ATEM)
            /// </summary>
            Normal,
            /// <summary>
            /// Do something out of the ordinary (details specified)
            /// </summary>
            Custom
        }

        /// <summary>
        /// What to do when the clip if finished
        /// </summary>
        public enum WhenDoneAction
        {
            /// <summary>
            /// Cut to Input 1 on the ATEM, preview Input 2
            /// </summary>
            Take1Preview2,
            /// <summary>
            /// Cut to Input 2 on the ATEM, preview Input 1
            /// </summary>
            Take2Preview1,
            /// <summary>
            /// Cut to Media Player 1 on the ATEM, preview Input 1
            /// </summary>
            TakeMP1Preview1,
            /// <summary>
            /// Cut to Media Player 2 on the ATEM, preview Input 1
            /// </summary>
            TakeMP2Preview1,
            /// <summary>
            /// Run the next clip in the playlist immediately
            /// </summary>
            RunNextClip,
            /// <summary>
            /// Take no action at the end of the clip (leave clip input in the ATEM program)
            /// </summary>
            NoAction
        }

        /// <summary>
        /// Order of the clip in the overall playlist
        /// </summary>
        public int Sequence { get; set; }

        /// <summary>
        /// Full path and file of the video clip
        /// </summary>
        public string FullFilespec { get; set; }

        /// <summary>
        /// What to do when the clip is completed
        /// </summary>
        public WhenDoneAction WhenDone { get; set; }

        /// <summary>
        /// Playback duration of the video clip
        /// </summary>
        public int LengthInSeconds { get; set; }

        /// <summary>
        /// Human-readable description of the WhenDoneAction
        /// </summary>
        public string WhenDoneCaption
        {
            get
            {
                string result = string.Empty;
                switch (WhenDone)
                {
                    case WhenDoneAction.Take1Preview2:
                        result = "Take 1 / Preview 2";
                        break;
                    case WhenDoneAction.Take2Preview1:
                        result = "Take 2 / Preview 1";
                        break;
                    case WhenDoneAction.TakeMP1Preview1:
                        result = "Take MP1 / Preview 1";
                        break;
                    case WhenDoneAction.TakeMP2Preview1:
                        result = "Take MP2 / Preview 1";
                        break;
                    case WhenDoneAction.RunNextClip:
                        result = "Run Next Clip";
                        break;
                    case WhenDoneAction.NoAction:
                        result = "No Action";
                        break;
                    default:
                        break;
                }
                return result;
            }
        }

        /// <summary>
        /// Human-readable description of what macro to run when the clip finishes playing
        /// </summary>
        public string WhenDoneMacroCaption
        {
            get
            {
                string result = string.Empty;
                if (this.WhenDoneExecuteMacro && !this.WhenDoneMacroName.Equals("(none)"))
                {
                    result = "When done, run macro: " + WhenDoneMacroName;
                }
                return result;
            }
        }

        /// <summary>
        /// File name of the video clip (path information removed)
        /// </summary>
        public string Name
        {
            get
            {
                // Extract the file name and extension from the full filespec...
                return Path.GetFileName(FullFilespec);
            }
        }

        /// <summary>
        /// Full path and filespec of the preview thumbnail file
        /// </summary>
        public string PreviewFile { get; set; }

        /// <summary>
        /// What type of action to take when the clip is to be run
        /// </summary>
        public RunAction Run { get; set; }

        /// <summary>
        /// Custom On Run action: Bring the clip input to the Program feed of the ATEM
        /// </summary>
        public bool OnRunTakeClip { get; set; }

        /// <summary>
        /// Custom On Run action: Begin video clip playback
        /// </summary>
        public bool OnRunRollClip { get; set; }

        /// <summary>
        /// Custom On Run action: Execute the selected ATEM macro script
        /// </summary>
        public bool OnRunExecuteMacro { get; set; }

        /// <summary>
        /// The name of the ATEM macro script to be executed as part of a custom On Run action
        /// </summary>
        public string OnRunMacroName { get; set; }

        /// <summary>
        /// Custom When Done action: Execute the selected ATEM macro script
        /// </summary>
        public bool WhenDoneExecuteMacro { get; set; }

        /// <summary>
        /// The name of the ATEM macro script to be executed as part of a custom When Done action
        /// </summary>
        public string WhenDoneMacroName { get; set; }

        /// <summary>
        /// Whether the item should be started automatically based on time of day, as long as this item is the cued item
        /// </summary>
        public bool WhenCuedStartOnClock { get; set; }

        /// <summary>
        /// The time of day after which the item should be started automatically, assuming it is the cued item at that time (00:00:00) default, any time of day for practical purposes.
        /// </summary>
        public string CuedStartTime { get; set; }

        public PlaylistItem()
        {
            // Apply the default.
            WhenDone = WhenDoneAction.Take1Preview2;
            PreviewFile = string.Empty;     // Until it is set explicitly.
            FullFilespec = string.Empty;    // ditto
            Run = RunAction.Normal;
            OnRunRollClip = true;
            OnRunTakeClip = true;
            OnRunMacroName = string.Empty;
            WhenDoneMacroName = string.Empty;
            WhenCuedStartOnClock = false;
            CuedStartTime = new TimeOnly(0,0).ToString("HH:mm:ss");
        }

        /// <summary>
        /// Human-readable description of the action to take on running a clip
        /// </summary>
        public string OnRunCaption 
        {
            get
            {
                string result = string.Empty;
                if (Run == RunAction.Normal)
                {
                    result = "Roll Clip, Take Clip (Normal)";
                }
                else
                {
                    List<string> actions = [];
                    if (WhenCuedStartOnClock)
                    {
                        actions.Add("Auto start at " + CuedStartTime);
                    }
                    if (OnRunRollClip)
                    {
                        actions.Add("Roll Clip");
                    }
                    if (OnRunTakeClip)
                    {
                        actions.Add("Take Clip");
                    }
                    if (OnRunExecuteMacro && OnRunMacroName.Length > 0)
                    {
                        actions.Add("Macro: " + OnRunMacroName);
                    }
                    if (actions.Count > 0)
                    {
                        for (int i = 0; i < actions.Count; i++)
                        {
                            result += actions[i];
                            if (i<actions.Count-1)
                            {
                                result += ", ";
                            }
                        }
                    }
                    else
                    {
                        result = "RUN: NO ACTIONS";
                    }
                }
                return result;
            }
        }
    }
}
