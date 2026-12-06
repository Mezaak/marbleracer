using System.Collections;
using System.Collections.Generic;
using MarbleRace.Core;
using MarbleRace.Data;
using MarbleRace.Marbles;
using MarbleRace.Track;
using UnityEngine;

namespace MarbleRace.Race
{
    /// <summary>
    /// Minimal race start used until the Race Manager (Phase 4): load the roster, spawn marbles,
    /// new seed, randomize obstacles, pack the hopper in random order, open the gate.
    /// </summary>
    public class SandboxRaceStarter : MonoBehaviour
    {
        [SerializeField] MarbleSpawner spawner;
        [SerializeField] SpawnArea spawnArea;
        [SerializeField] MarbleDefaults defaults;
        [SerializeField] float settleTime = 1.0f;
        [Tooltip("0 = new random seed every race. Any other value replays that race.")]
        [SerializeField] int fixedSeed;

        [Header("Demo (instead of the saved roster)")]
        [Tooltip("Use a generated demo roster instead of the player's saved marbles.json.")]
        [SerializeField] bool useDemoRoster = true;
        [Range(MarbleRoster.MinMarbles, MarbleRoster.MaxMarbles)]
        [SerializeField] int demoCount = 16;
        [SerializeField] Texture2D[] demoPhotos;

        public int Seed { get; private set; }
        public MarbleRoster Roster { get; private set; }

        IEnumerator Start()
        {
            Roster = useDemoRoster ? BuildDemoRoster() : MarbleRosterStore.Load(defaults);
            if (useDemoRoster)
                spawner.PhotoResolver = d => d.photoFile != null && d.photoFile.StartsWith("demo:")
                    ? demoPhotos[int.Parse(d.photoFile.Substring(5)) % demoPhotos.Length]
                    : MarbleImageStore.Load(d.photoFile);

            var marbles = new List<Marble>(spawner.Spawn(Roster));

            Seed = RaceRandom.BeginRace(fixedSeed == 0 ? (int?)null : fixedSeed);
            RaceRandom.RandomizeScene();
            spawnArea.CloseGate();
            spawnArea.Arrange(marbles);

            yield return new WaitForSeconds(settleTime);

            spawnArea.OpenGate();
            RaceSimulation.Start();
            foreach (var m in marbles) m.Release();
        }

        MarbleRoster BuildDemoRoster()
        {
            var roster = MarbleRosterStore.CreateDefault(defaults);
            while (roster.Count > demoCount) roster.marbles.RemoveAt(roster.Count - 1);
            while (roster.Count < demoCount) roster.Add();
            // a few photo faces to exercise the picture path
            if (demoPhotos != null)
                for (int i = 0; i < demoPhotos.Length && i * 5 + 4 < roster.Count; i++)
                {
                    var m = roster.marbles[i * 5 + 4];
                    m.face = MarbleFaceKind.Photo;
                    m.photoFile = "demo:" + i;
                }
            roster.Validate();
            return roster;
        }
    }
}
