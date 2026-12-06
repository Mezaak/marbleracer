using System;
using System.Collections.Generic;
using UnityEngine;

namespace MarbleRace.Scenery
{
    public enum DecorLayout { Scatter, Rows }
    public enum WeatherKind { None, Snow, Dust, Leaves, Pollen }

    /// <summary>One kind of decoration scattered on the ground behind the track.</summary>
    [Serializable]
    public class DecorGroup
    {
        public string name;
        public GameObject[] prefabs;
        public DecorLayout layout = DecorLayout.Scatter;
        [Tooltip("Scatter: objects per 10 square units. Rows: spacing along a row.")]
        public float density = 1f;
        public Vector2 scale = Vector2.one;
        [Tooltip("0 = right behind the track, 1 = the horizon.")]
        public Vector2 depth = new Vector2(0f, 1f);
        [Tooltip("Rows only: distance between rows (in depth units).")]
        public float rowGap = 4f;
        [Tooltip("Also place in front of the track (small things only).")]
        public bool front;
        public bool onWater;
        public bool randomYaw = true;
        [Tooltip("Rows: base yaw (180 = front faces the camera).")]
        public float yaw = 180f;
        public float minSpacing = 0.8f;
        public bool castShadows = true;
    }

    /// <summary>A flat band on the ground (road, sidewalk, path, shore foam).</summary>
    [Serializable]
    public class GroundStripe
    {
        public float depth;     // 0..1 like DecorGroup.depth
        public float width = 1f;
        public Material material;
    }

    /// <summary>
    /// Look of the world around a track: sky, light, fog, ground, water, distant mountains,
    /// clouds, decor and weather. Tracks name their theme by id in the JSON ("theme").
    /// </summary>
    [CreateAssetMenu(menuName = "MarbleRace/Track Theme")]
    public class TrackTheme : ScriptableObject
    {
        public string id = "meadow";
        public string displayName = "Çayır";

        [Header("Sky + light")]
        public Material skyMaterial;
        public Color horizon = new Color(0.75f, 0.85f, 0.95f);
        public Color fogColor = new Color(0.75f, 0.85f, 0.95f);
        [Tooltip("Fog start / end as a fraction of the distance to the horizon.")]
        public float fogNear = 0.55f, fogFar = 1.5f;
        public Color sunColor = Color.white;
        public float sunIntensity = 1.2f;
        public Vector3 sunEuler = new Vector3(50f, -30f, 0f);
        public Color ambientSky = new Color(0.7f, 0.75f, 0.85f);
        public Color ambientEquator = new Color(0.55f, 0.6f, 0.6f);
        public Color ambientGround = new Color(0.35f, 0.35f, 0.3f);

        [Header("Ground")]
        public Material ground;
        public Material water;
        [Tooltip("Where the water starts, 0..1 of the depth to the horizon. Negative = no water.")]
        public float waterFrom = -1f;
        public GroundStripe[] stripes = Array.Empty<GroundStripe>();

        [Header("Far away")]
        public Material mountain;
        public Material mountainCap;
        public int mountains;
        public Vector2 mountainHeight = new Vector2(6f, 12f);
        public Material cloud;
        public int clouds;

        [Header("Decor")]
        public List<DecorGroup> decor = new List<DecorGroup>();

        [Header("Weather")]
        public WeatherKind weather;
        public Material weatherMaterial;
        public Color weatherColor = Color.white;
        public float weatherRate = 40f;
    }
}
