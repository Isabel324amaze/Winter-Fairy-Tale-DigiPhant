// Winter Fairy Tale - a tiny static channel from the team's runtime (e.g. Isabel's in-world jigsaw) to our story glue,
// so their code needs no reference to our objects:  StoryEvents.Raise("puzzleSolved");
using System;
using System.Collections.Generic;

namespace WinterFairyTale
{
    public static class StoryEvents
    {
        public static event Action<string> OnEvent;
        static readonly HashSet<string> raised = new HashSet<string>();

        public static void Raise(string name)
        {
            raised.Add(name);
            OnEvent?.Invoke(name);
        }

        /// <summary>Was it raised since the last Clear (ride reset / play start)?</summary>
        public static bool Was(string name) { return raised.Contains(name); }
        public static void Clear(string name) { raised.Remove(name); }
        public static void ClearAll() { raised.Clear(); }
    }
}
