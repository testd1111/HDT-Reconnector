using System;
using System.Collections;
using System.Reflection;

using Hearthstone_Deck_Tracker.API;

namespace HDT_Reconnector
{
    internal class BattlegroundsBoardStat
    {
        private const string BoardStateProperty = "LastKnownBoardState";
        private const string BoardStateField = "<LastKnownBoardState>k__BackingField";
        private IDictionary lastKnownBoardState;

        private static IDictionary GetBoardState(object boardState)
        {
            if (boardState == null)
                return null;

            var flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            var property = boardState.GetType().GetProperty(BoardStateProperty, flags);
            if (property != null)
                return property.GetValue(boardState, null) as IDictionary;

            return Utils.GetFieldValue(boardState, BoardStateField) as IDictionary;
        }

        public bool TrySaveBoardStat()
        {
            Clear();

            var boardState = Utils.GetFieldValue(Core.Game, "_battlegroundsBoardState");
            var currentState = GetBoardState(boardState);
            if (currentState == null || currentState.Count == 0)
                return false;

            var snapshot = new Hashtable();
            foreach (DictionaryEntry entry in currentState)
                snapshot[entry.Key] = entry.Value;

            lastKnownBoardState = snapshot;
            return true;
        }

        public bool RestoreBoardStat()
        {
            if (lastKnownBoardState == null)
                return false;

            var boardState = Utils.GetFieldValue(Core.Game, "_battlegroundsBoardState");
            var currentState = GetBoardState(boardState);
            if (currentState == null)
                return false;

            var restored = 0;
            foreach (DictionaryEntry entry in lastKnownBoardState)
            {
                if (currentState.Contains(entry.Key))
                    continue;

                currentState[entry.Key] = entry.Value;
                restored++;
            }

            PluginLog.Info(String.Format(
                "Restored {0} Battlegrounds board snapshots",
                restored));
            Clear();
            return true;
        }

        public void Clear()
        {
            lastKnownBoardState = null;
        }
    }
}
