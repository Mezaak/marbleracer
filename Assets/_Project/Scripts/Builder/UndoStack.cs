using System.Collections.Generic;

namespace MarbleRace.Builder
{
    /// <summary>Whole-track JSON snapshots. Tracks are small, so this is simple and always correct.</summary>
    public class UndoStack
    {
        readonly List<string> _undo = new List<string>();
        readonly List<string> _redo = new List<string>();
        readonly int _limit;

        public UndoStack(int limit = 60) => _limit = limit;

        public bool CanUndo => _undo.Count > 0;
        public bool CanRedo => _redo.Count > 0;

        /// <summary>Record the state *before* a change.</summary>
        public void Push(string before)
        {
            if (_undo.Count > 0 && _undo[_undo.Count - 1] == before) return;
            _undo.Add(before);
            if (_undo.Count > _limit) _undo.RemoveAt(0);
            _redo.Clear();
        }

        public string Undo(string current)
        {
            if (!CanUndo) return null;
            var s = _undo[_undo.Count - 1];
            _undo.RemoveAt(_undo.Count - 1);
            _redo.Add(current);
            return s;
        }

        public string Redo(string current)
        {
            if (!CanRedo) return null;
            var s = _redo[_redo.Count - 1];
            _redo.RemoveAt(_redo.Count - 1);
            _undo.Add(current);
            return s;
        }

        public void Clear()
        {
            _undo.Clear();
            _redo.Clear();
        }
    }
}
