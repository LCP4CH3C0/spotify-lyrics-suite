using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security;
using System.Security.Principal;

namespace SpotifyLyrics
{
    /// <summary>Shortcuts (.lnk), through the Windows Script Host object that makes them.</summary>
    public static class Shortcut
    {
        public static void Create(string path, string target, string arguments, string description, string icon = null, bool minimized = false)
        {
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
            try
            {
                var link = shell.CreateShortcut(path);
                link.TargetPath = target;
                link.Arguments = arguments ?? "";
                link.WorkingDirectory = Path.GetDirectoryName(target);
                link.Description = description;
                if (minimized) link.WindowStyle = 7;
                if (icon != null) link.IconLocation = icon;
                link.Save();
            }
            finally { Marshal.FinalReleaseComObject(shell); }
        }
    }

    /// <summary>The scheduled task that puts the extensions back after a Spotify update.</summary>
    public static class RepairTask
    {
        private static dynamic Folder()
        {
            dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service", true));
            service.Connect();
            return service.GetFolder("\\");
        }

        public static bool Exists(string name)
        {
            try { return Folder().GetTask(name) != null; }
            catch (IOException) { return false; } // FileNotFoundException: no such task
            catch (COMException) { return false; }
        }

        /// <summary>At logon of this user, 30 seconds later, without administrator rights.</summary>
        public static void Register(string name, string exe)
        {
            string user;
            using (var identity = WindowsIdentity.GetCurrent()) user = identity.User.Value;
            var xml = $@"<?xml version=""1.0"" encoding=""UTF-16""?>
<Task version=""1.2"" xmlns=""http://schemas.microsoft.com/windows/2004/02/mit/task"">
  <RegistrationInfo>
    <Description>Puts the Spotify lyrics extensions (Lyrics Color, Lyrics Study, Audio Visualizer) back after a Spotify update. Does nothing when Spotify did not lose them. Turn it off in the Spotify Lyrics Extensions app.</Description>
  </RegistrationInfo>
  <Triggers>
    <LogonTrigger><Enabled>true</Enabled><UserId>{user}</UserId><Delay>PT30S</Delay></LogonTrigger>
  </Triggers>
  <Principals>
    <Principal id=""Author""><UserId>{user}</UserId><LogonType>InteractiveToken</LogonType><RunLevel>LeastPrivilege</RunLevel></Principal>
  </Principals>
  <Settings>
    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
    <ExecutionTimeLimit>PT15M</ExecutionTimeLimit>
  </Settings>
  <Actions Context=""Author"">
    <Exec><Command>""{SecurityElement.Escape(exe)}""</Command><Arguments>--repair</Arguments></Exec>
  </Actions>
</Task>";
            Folder().RegisterTask(name, xml, 6 /* create or update */, null, null, 3 /* interactive token */, null);
        }

        public static void Remove(string name)
        {
            if (Exists(name)) Folder().DeleteTask(name, 0);
        }
    }
}
