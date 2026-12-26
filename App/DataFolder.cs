using System;
using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;

namespace StandbyApp
{
    // %ProgramData%\<app>, only for administrators: the app runs elevated, so a program without elevation must not be able to
    // change its files or redirect its writes with links. A folder that somebody else made is not used.
    public static class DataFolder
    {
        // null: there is no safe folder, so settings and log are not kept.
        public static readonly string Path = Prepare();
        public static string Problem { get; private set; }

        static string Prepare()
        {
            try
            {
                var admins = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
                var system = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
                var acl = new DirectorySecurity();
                acl.SetAccessRuleProtection(true, false);
                acl.SetOwner(admins);
                foreach (var sid in new[] { admins, system })
                    acl.AddAccessRule(new FileSystemAccessRule(sid, FileSystemRights.FullControl, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
                var d = new DirectoryInfo(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), App.Name));
                if (!d.Exists) { d.Create(acl); d.Refresh(); }
                var owner = d.GetAccessControl(AccessControlSections.Owner).GetOwner(typeof(SecurityIdentifier));
                if ((d.Attributes & FileAttributes.ReparsePoint) != 0 || !(admins.Equals(owner) || system.Equals(owner)))
                {
                    Problem = d.FullName + " was not made by an administrator. Delete it and start " + App.Name + " again; until then settings are not saved.";
                    return null;
                }
                // Also when somebody loosened it later.
                d.SetAccessControl(acl);
                return d.FullName;
            }
            catch (Exception ex) { Problem = "Settings are not saved: " + ex.Message; return null; }
        }
    }
}
