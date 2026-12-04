using System;

namespace TrayDrop.Services
{
    internal static class AppDataDirectory
    {
        public static string Path
        {
            get
            {
#if TRAYDROP_UNPACKAGED
                return System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "TrayDrop");
#else
                return Windows.Storage.ApplicationData.Current.LocalFolder.Path;
#endif
            }
        }
    }
}
