using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Reflection;

using Core = Hearthstone_Deck_Tracker.API.Core;
using Entity = Hearthstone_Deck_Tracker.Hearthstone.Entities.Entity;
using Hearthstone_Deck_Tracker.Utility.Logging;
using BobsBuddy.Simulation;

namespace HDT_Reconnector
{
    internal class BobsBuddyHelper
    {
		private static BobsBuddyHelper _instance;
		private Input input;
        private bool hasSavedInput;
        private int savedTurn;

        public static BobsBuddyHelper Instance
		{
			get
			{
				if (_instance == null)
				{
					_instance = new BobsBuddyHelper();
				}

				return _instance;
			}
		}

		private static readonly Type[] GetInstanceParameterTypes = { typeof(Guid), typeof(int), typeof(bool) };

		private static MethodInfo GetInvokerGetInstanceMethod()
        {
            return Utils.GetTypeMethod(
                "Hearthstone_Deck_Tracker.BobsBuddy.BobsBuddyInvoker",
                "GetInstance",
                GetInstanceParameterTypes);
        }

		private static object GetInvokerInstance(Guid gameId, int turn, bool createInstanceIfNoneFound)
        {
            var getInstance = GetInvokerGetInstanceMethod();
            if (getInstance == null)
            {
				PluginLog.Error("BobsBuddyInvoker.GetInstance was not found");
				return null;
            }

            object[] parameters = { gameId, turn, createInstanceIfNoneFound };
            object obj = getInstance.Invoke(null, parameters);
            if (obj == null)
            {
				PluginLog.Error("BobsBuddyInvoker instance not found");
				return null;
            }

			return obj;
        }

		public bool SaveInput()
        {
			ClearSavedInput();
			if (!Core.Game.IsBattlegroundsCombatPhase)
				return false;

			PluginLog.Info("Saving BobsBuddy Input");

			var gameStats = Core.Game.CurrentGameStats;
			if (gameStats == null)
				return false;

			var turn = Core.Game.GetTurnNumber();

			if (turn < 0)
				return false;

			var obj = GetInvokerInstance(gameStats.GameId, turn, false);
			if (obj == null) {
				return false;
            }

			input = Utils.GetFieldValue(obj, "_input") as Input;
            if (input == null)
                return false;

            savedTurn = turn;
            hasSavedInput = true;
            return true;
        }

        public enum RestoreResult { Restored, AlreadyPresent, NotReady, IncompatibleApi }

		public RestoreResult RestoreInput(Guid currentGameId)
        {
            if (!hasSavedInput || input == null || currentGameId == Guid.Empty)
				return RestoreResult.NotReady;

            var getInstance = GetInvokerGetInstanceMethod();
            if (getInstance == null)
                return RestoreResult.IncompatibleApi;
            var obj = getInstance.Invoke(null, new object[] { currentGameId, savedTurn, true });
            if (obj == null)
                return RestoreResult.NotReady;

            var field = obj.GetType().GetField("_input", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (field == null || !field.FieldType.IsInstanceOfType(input))
                return RestoreResult.IncompatibleApi;
            if (field.GetValue(obj) != null)
                return RestoreResult.AlreadyPresent;

            field.SetValue(obj, input);
            return RestoreResult.Restored;
        }

        public void ClearSavedInput()
        {
            input = null;
            hasSavedInput = false;
            savedTurn = 0;
        }
    }
}
