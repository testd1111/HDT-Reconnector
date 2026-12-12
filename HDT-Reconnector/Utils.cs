using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Security.Principal;
using System.Reflection;

using Hearthstone_Deck_Tracker.Utility.Logging;
using System.Windows;
using WPFLocalizeExtension.Engine;

namespace HDT_Reconnector
{
    internal class Utils
    {
        public static readonly Point Resolution = new Point(1920, 1080);
        private static readonly Dictionary<string, string> Cache = new Dictionary<string, string>();
        public static bool IsElevated()
        {
            bool isElevated;

            using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
            {
                WindowsPrincipal principal = new WindowsPrincipal(identity);
                isElevated = principal.IsInRole(WindowsBuiltInRole.Administrator);
            }

            return isElevated;
        }

        public static string GetLoc(string key, bool upper = false)
		{
			var culture = LocalizeDictionary.Instance.Culture;
			var cacheKey = (culture?.Name ?? string.Empty) + "|" + key;
			if(!Cache.TryGetValue(cacheKey, out var str))
			{
				str = LocalizeDictionary.Instance.GetLocalizedObject("HDT-Reconnector", "Strings", key, culture)?.ToString();
				Cache[cacheKey] = str;
			}
			if(str == null)
				return string.Empty;
			return upper ? str.ToUpper(culture) : str;
		}

        public static MethodInfo GetTypeMethod(string name, string methodName, Type[] parameterTypes = null)
        {
            var type = typeof(Log).Assembly.GetType(name);
            return GetKnownTypeMethod(type, methodName, parameterTypes);
        }

        public static MethodInfo GetKnownTypeMethod(Type type, string methodName, Type[] parameterTypes = null)
        {
            if (type == null || string.IsNullOrEmpty(methodName))
                return null;

            var bindingFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
            if (parameterTypes != null)
                return type.GetMethod(methodName, bindingFlags, null, parameterTypes, null);

            return type.GetMethod(methodName, bindingFlags);
        }

        public static object GetFieldValue(object obj, string name) {
            if (obj == null || string.IsNullOrEmpty(name))
                return null;

            // Set the flags so that private and public fields from instances will be found
            var bindingFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
            var field = obj.GetType().GetField(name, bindingFlags);
            return field?.GetValue(obj);
        }

        public static bool TrySetFieldValue(object obj, string name, object value) {
            if (obj == null || string.IsNullOrEmpty(name))
                return false;

            var bindingFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
            var field = obj.GetType().GetField(name, bindingFlags);
            if (field == null)
                return false;

            field.SetValue(obj, value);
            return true;
        }

        public static bool PointInsideControl(Point pos, double actualWidth, double actualHeight, Thickness margin)
			=> pos.X > 0 - margin.Left && pos.X < actualWidth + margin.Right && (pos.Y > 0 - margin.Top && pos.Y < actualHeight + margin.Bottom);
    }
}
