using System;
using System.Collections.Generic;
using MarbleRace.Data;
using UnityEngine;

namespace MarbleRace.Marbles
{
    /// <summary>
    /// Turns a MarbleRoster into live marbles: pooled instances, appearance (colour + face),
    /// identity and name labels. Positioning is the SpawnArea's job.
    /// </summary>
    public class MarbleSpawner : MonoBehaviour
    {
        [SerializeField] Marble marblePrefab;
        [SerializeField] MarbleLabel labelPrefab;
        [SerializeField] MarbleIconLibrary icons;
        [SerializeField] MarbleLabelMode labelMode = MarbleLabelMode.NumberAndName;
        [SerializeField] Transform container;

        /// <summary>Optional override for photo lookup (e.g. demo pictures). Default: MarbleImageStore.</summary>
        public Func<MarbleData, Texture> PhotoResolver;

        readonly List<Marble> _live = new List<Marble>();
        readonly Stack<Marble> _pool = new Stack<Marble>();
        readonly Dictionary<Marble, MarbleLabel> _labels = new Dictionary<Marble, MarbleLabel>();

        public IReadOnlyList<Marble> Marbles => _live;
        public MarbleLabelMode LabelMode
        {
            get => labelMode;
            set { labelMode = value; foreach (var kv in _labels) kv.Value.Bind(kv.Key, labelMode); }
        }

        public IReadOnlyList<Marble> Spawn(MarbleRoster roster)
        {
            Clear();
            if (!container) container = transform;
            for (int i = 0; i < roster.marbles.Count && i < MarbleRoster.MaxMarbles; i++)
            {
                var data = roster.marbles[i];
                var m = _pool.Count > 0 ? _pool.Pop() : Instantiate(marblePrefab, container);
                m.gameObject.SetActive(true);
                m.name = $"Marble_{data.number:00}_{data.name}";
                m.Setup(data);
                m.GetComponent<MarbleVisual>().Show(data, ResolveFace(data), icons ? icons.digitAtlas : null);

                if (labelPrefab)
                {
                    if (!_labels.TryGetValue(m, out var label))
                    {
                        label = Instantiate(labelPrefab, container);
                        _labels[m] = label;
                    }
                    label.name = "Label_" + data.number;
                    label.Bind(m, labelMode);
                }
                _live.Add(m);
            }
            return _live;
        }

        public void Clear()
        {
            foreach (var m in _live)
            {
                if (!m) continue;
                m.gameObject.SetActive(false);
                if (_labels.TryGetValue(m, out var l) && l) l.gameObject.SetActive(false);
                _pool.Push(m);
            }
            _live.Clear();
        }

        Texture ResolveFace(MarbleData data)
        {
            switch (data.face)
            {
                case MarbleFaceKind.Icon: return icons ? icons.Get(data.iconId) : null;
                case MarbleFaceKind.Photo: return PhotoResolver != null ? PhotoResolver(data) : MarbleImageStore.Load(data.photoFile);
                default: return null;
            }
        }
    }
}
