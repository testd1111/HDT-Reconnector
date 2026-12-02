using Hearthstone_Deck_Tracker.Utility.Logging;
using System;
using System.Runtime.CompilerServices;

namespace HDT_Reconnector
{
    internal static class PluginLog
    {
        private const string Source = "REC";

        public static void Info(string message, [CallerMemberName] string memberName = "")
        {
            Log.Info(message, memberName, Source);
        }

        public static void Error(string message, [CallerMemberName] string memberName = "")
        {
            Log.Error(message, memberName, Source);
        }

        public static void Error(Exception ex, [CallerMemberName] string memberName = "")
        {
            Log.Error(ex, memberName, Source);
        }
    }
}
