using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Xml;
using Mooseware.ClipRunner.VlcApi;
using Mooseware.ClipRunner.AtemApi;
using Microsoft.VisualBasic;

namespace Mooseware.ClipRunner.DevConsole
{
    class Program
    {
        static async Task Main(string[] args)
        {
            Console.WriteLine("Hello World!");
            string arglist = "|";
            foreach (var arg in args)
            {
                arglist += args + "|";
            }
            Console.WriteLine(arglist);

            ////StringBuilder sb;
            ////Switcher atem = new Switcher();

            ////sb = atem.GetInputDetails();

            ////Console.WriteLine(sb.ToString());

            Console.WriteLine("^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^");

            VlcPlayer player = new VlcPlayer(new Uri("http://127.0.0.1:8080"), "pwd");
            await player.TestConnection();
            Console.WriteLine("Connection Status=" + player.Connection.ToString());

            await player.CheckPlayHeadStatus();
            await player.ReadPlaylist();
            //bool foundIt = await player.PlayTrack(70);
            //Console.WriteLine(foundIt ? "Found it!" : "Couldn't find it.");

            //Console.WriteLine("CurrentPlaylistID=" + player.LatestPlayHeadStatus.CurrentPlaylistID.ToString());
            //Console.WriteLine("FullScreen       =" + player.LatestPlayHeadStatus.FullScreen.ToString());
            //Console.WriteLine("Length           =" + player.LatestPlayHeadStatus.Length.ToString());
            //Console.WriteLine("Position         =" + player.LatestPlayHeadStatus.Position.ToString());
            //Console.WriteLine("Remaining        =" + player.LatestPlayHeadStatus.Remaining.ToString());
            //Console.WriteLine("State            =" + player.LatestPlayHeadStatus.State.ToString());
            //Console.WriteLine("State            =" + player.LatestPlayHeadStatus.StatusCode.ToString());

            //await player.StopPlayback();

            //string[] listOfClips = new string[]{
            //    "file:///C:/SolelTV/VideoToStream/2020-05-15%20Kitah%20Aleph/Clip%2001-Susan.%20Top%20of%20Pg%2023.MOV",
            //    "file:///C:/SolelTV/VideoToStream/2020-05-15%20Kitah%20Aleph/Clip%2002-Julia%20bottom%20Pg%2023.mp4",
            //    "file:///C:/SolelTV/VideoToStream/2020-05-15%20Kitah%20Aleph/Clip%2003-Jacob%20page%2034.MOV",
            //    "file:///C:/SolelTV/VideoToStream/2020-05-15%20Kitah%20Aleph/Clip%2004-Skyklar%20pg%2036.MOV",
            //    "file:///C:/SolelTV/VideoToStream/2020-05-15%20Kitah%20Aleph/Clip%2005-Ephraim_pg42.mov",
            //    "file:///C:/SolelTV/VideoToStream/2020-05-15%20Kitah%20Aleph/Clip%2006-Clara%20Reader's%20Kaddish.MOV",
            //    "file:///C:/SolelTV/VideoToStream/2020-05-15%20Kitah%20Aleph/Clip%2007-Josh%20Page%2052.mp4",
            //    "file:///C:/SolelTV/VideoToStream/2020-05-15%20Kitah%20Aleph/Clip%2008-Logan%20prayer%20for%20the%20state%20of%20israel.mp4",
            //    "file:///C:/SolelTV/VideoToStream/2020-05-15%20Kitah%20Aleph/Clip%2009-Educators%20Remarks.mp4",
            //    "file:///C:/SolelTV/VideoToStream/2020-05-15%20Kitah%20Aleph/Clip%2010-Josh%20Page%20163.mp4",
            //};
            //await player.LoadPlaylist(listOfClips);

            //Console.WriteLine("Loaded " + player.Playlist.Count.ToString() + " clips to the playlist.");

            //int i = 0;
            //foreach (var track in player.Playlist.Values)
            //{
            //    i++;
            //    Console.WriteLine("Track " + i.ToString() + ": ID=" + track.ID.ToString()
            //        + " Name=" + track.Name + " (" + track.Duration.ToString() + " seconds)");
            //}

            for (int i = 0; i < player.Playlist.Count; i++)
            {
                int j = i + 1;
                Track track = player.GetTrackBySequence(i);
                Console.WriteLine("Track " + j.ToString() + ": ID=" + track.ID.ToString()
                    + " Name=" + track.Name + " (" + track.Duration.ToString() + " seconds)");
            }

            //Console.WriteLine(player.DebugMessage);

            await player.CueUpTrack(4);

            ////string RawXml = "<?xml version=\"1.0\" encoding=\"utf - 8\" standalone=\"yes\" ?>"
            ////                + "<node ro = \"rw\" name = \"\" id = \"0\" >"
            ////                + "<node ro = \"ro\" name = \"Playlist\" id = \"1\" >"
            ////                + "<leaf ro = \"rw\" name = \"Clip 01-Susan. Top of Pg 23.MOV\" id = \"4\" duration = \"85\" uri = \"file:///C:/SolelTV/VideoToStream/2020-05-15%20Kitah%20Aleph/Clip%2001-Susan.%20Top%20of%20Pg%2023.MOV\" />"
            ////                + "<leaf ro = \"rw\" name = \"Clip 02-Julia bottom Pg 23.mp4\" id = \"5\" duration = \"64\" uri = \"file:///C:/SolelTV/VideoToStream/2020-05-15%20Kitah%20Aleph/Clip%2002-Julia%20bottom%20Pg%2023.mp4\" />"
            ////                + "<leaf ro = \"rw\" name = \"Clip 03-Jacob page 34.MOV\" id = \"6\" duration = \"41\" uri = \"file:///C:/SolelTV/VideoToStream/2020-05-15%20Kitah%20Aleph/Clip%2003-Jacob%20page%2034.MOV\" />"
            ////                + "<leaf ro = \"rw\" name = \"Clip 04-Skyklar pg 36.MOV\" id = \"7\" duration = \"67\" uri = \"file:///C:/SolelTV/VideoToStream/2020-05-15%20Kitah%20Aleph/Clip%2004-Skyklar%20pg%2036.MOV\" />"
            ////                + "<leaf ro = \"rw\" name = \"Clip 05-Ephraim_pg42.mov\" id = \"8\" duration = \"80\" uri = \"file:///C:/SolelTV/VideoToStream/2020-05-15%20Kitah%20Aleph/Clip%2005-Ephraim_pg42.mov\" />"
            ////                + "<leaf ro = \"rw\" name = \"Clip 06-Clara Reader&#39;s Kaddish.MOV\" id = \"9\" duration = \"72\" uri = \"file:///C:/SolelTV/VideoToStream/2020-05-15%20Kitah%20Aleph/Clip%2006-Clara%20Reader&#39;s%20Kaddish.MOV\" />"
            ////                + "<leaf ro = \"rw\" name = \"Clip 07-Josh Page 52.mp4\" id = \"10\" duration = \"25\" uri = \"file:///C:/SolelTV/VideoToStream/2020-05-15%20Kitah%20Aleph/Clip%2007-Josh%20Page%2052.mp4\" />"
            ////                + "<leaf ro = \"rw\" name = \"Clip 08-Logan prayer for the state of israel.mp4\" id = \"11\" duration = \"69\" uri = \"file:///C:/SolelTV/VideoToStream/2020-05-15%20Kitah%20Aleph/Clip%2008-Logan%20prayer%20for%20the%20state%20of%20israel.mp4\" />"
            ////                + "<leaf ro = \"rw\" name = \"Clip 09-Educators Remarks.mp4\" id = \"12\" duration = \"53\" uri = \"file:///C:/SolelTV/VideoToStream/2020-05-15%20Kitah%20Aleph/Clip%2009-Educators%20Remarks.mp4\" />"
            ////                + "<leaf ro = \"rw\" name = \"Clip 10-Josh Page 163.mp4\" id = \"3\" duration = \"39\" uri = \"file:///C:/SolelTV/VideoToStream/2020-05-15%20Kitah%20Aleph/Clip%2010-Josh%20Page%20163.mp4\" />"
            ////                + "</node>"
            ////                + "<node ro = \"ro\" name = \"Media Library\" id = \"2\" >"
            ////                + "</node>" 
            ////                + "</node>";

            ////using StringReader str = new StringReader(RawXml);
            ////using XmlReader xml = XmlReader.Create(str);
            ////while (xml.Read())
            ////{
            ////    switch (xml.NodeType)
            ////    {
            ////        case XmlNodeType.Element:
            ////            if (xml.Name == "leaf")
            ////            {
            ////                Console.WriteLine(" - id      =" + xml.GetAttribute("id") ?? "{null}");
            ////                Console.WriteLine(" - name    =" + xml.GetAttribute("name") ?? "{null}");
            ////                Console.WriteLine(" - duration=" + xml.GetAttribute("duration") ?? "{null}");
            ////                Console.WriteLine(" - uri     =" + xml.GetAttribute("uri") ?? "{null}");
            ////            }
            ////            break;
            ////        default:
            ////            break;
            ////    }
            ////}
        }
    }
}
