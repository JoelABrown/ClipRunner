using System;
using System.Collections.Generic;
using System.IO;

namespace Mooseware.ClipRunner
{
    [Serializable]
    public class PlaylistItem
    {
        public enum RunAction
        {
            Normal,
            Custom
        }

        public enum WhenDoneAction
        {
            Take1Preview2,
            Take2Preview1,
            TakeMP1Preview1,
            TakeMP2Preview1,
            RunNextClip,
            NoAction
        }

        public int Sequence { get; set; }

        public string FullFilespec { get; set; }

        public WhenDoneAction WhenDone { get; set; }

        public int LengthInSeconds { get; set; }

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

        public string Name
        {
            get
            {
                // Extract the file name and extension from the full filespec...
                return Path.GetFileName(FullFilespec);
            }
        }

        public string PreviewFile { get; set; }

        public RunAction Run { get; set; }

        public bool OnRunTakeClip { get; set; }

        public bool OnRunRollClip { get; set; }

        public bool OnRunExecuteMacro { get; set; }

        public string OnRunMacroName { get; set; }

        public bool WhenDoneExecuteMacro { get; set; }

        public string WhenDoneMacroName { get; set; }

        public PlaylistItem()
        {
            // Apply the default.
            WhenDone = WhenDoneAction.Take1Preview2;
            PreviewFile = string.Empty;     // Until it is set explicitly.
            Run = RunAction.Normal;
            OnRunRollClip = true;
            OnRunTakeClip = true;
            OnRunMacroName = string.Empty;
            WhenDoneMacroName = string.Empty;
        }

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
                    List<string> actions = new();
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
