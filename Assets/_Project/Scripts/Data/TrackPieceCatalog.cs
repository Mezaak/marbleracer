using System.Collections.Generic;
using UnityEngine;

namespace MarbleRace.Data
{
    public enum PieceCategory { Rampalar, Dalgalar, Uclar, Hareketli, Etkiler, Yapi }

    public enum PieceFlipMode
    {
        None,      // symmetric, flip does nothing
        Mirror,    // mirrored left/right (negative X scale)
        Reverse,   // not mirrored; the piece's own behaviour reverses (spin direction, push direction...)
    }

    [CreateAssetMenu(menuName = "MarbleRace/Track Piece Catalog", fileName = "TrackPieceCatalog")]
    public class TrackPieceCatalog : ScriptableObject
    {
        public List<TrackPieceDefinition> pieces = new List<TrackPieceDefinition>();

        Dictionary<string, TrackPieceDefinition> _map;

        public TrackPieceDefinition Get(string id)
        {
            if (_map == null || _map.Count != pieces.Count)
            {
                _map = new Dictionary<string, TrackPieceDefinition>();
                foreach (var p in pieces) if (p && !string.IsNullOrEmpty(p.id)) _map[p.id] = p;
            }
            return id != null && _map.TryGetValue(id, out var d) ? d : null;
        }

        public static string CategoryName(PieceCategory c) => c switch
        {
            PieceCategory.Rampalar => "Rampalar",
            PieceCategory.Dalgalar => "Dalga & Tümsek",
            PieceCategory.Uclar => "Uçlar & Huni",
            PieceCategory.Hareketli => "Hareketli",
            PieceCategory.Etkiler => "Zıplat & Hızlan",
            _ => "Yapı",
        };
    }
}
