using System;
using UnityEngine;

namespace MarbleRace.Marbles
{
    public enum MarbleState { Waiting, Racing, Finished }

    /// <summary>Core marble component: identity and race state. Physics lives on the Rigidbody2D.</summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D))]
    [DisallowMultipleComponent]
    public class Marble : MonoBehaviour
    {
        [SerializeField] int number;
        [SerializeField] string displayName = "Marble";

        public int Number { get => number; set => number = value; }
        public string DisplayName { get => displayName; set => displayName = value; }
        public MarbleRace.Data.MarbleData Data { get; private set; }
        public string Id => Data != null ? Data.id : name;
        public Color Color => Data != null ? Data.Color : Color.white;
        public MarbleState State { get; private set; } = MarbleState.Waiting;
        public bool IsRacing => State == MarbleState.Racing;
        public Rigidbody2D Body { get; private set; }
        public float Radius => _collider.radius * Mathf.Abs(transform.lossyScale.x);

        public event Action<Marble> Released;
        public event Action<Marble> Finished;

        CircleCollider2D _collider;

        void Awake()
        {
            Body = GetComponent<Rigidbody2D>();
            _collider = GetComponent<CircleCollider2D>();
        }

        /// <summary>Binds this marble to its roster entry.</summary>
        public void Setup(MarbleRace.Data.MarbleData data)
        {
            if (!Body) Awake();
            Data = data;
            number = data.number;
            displayName = data.name;
            State = MarbleState.Waiting;
        }

        /// <summary>Starts racing: chaos and anti-stuck switch on, start kick is applied.</summary>
        public void Release()
        {
            if (State != MarbleState.Waiting) return;
            State = MarbleState.Racing;
            Body.WakeUp();
            Released?.Invoke(this);
        }

        public void MarkFinished()
        {
            if (State != MarbleState.Racing) return;
            State = MarbleState.Finished;
            Finished?.Invoke(this);
        }

        public void ResetToWaiting(Vector2 position)
        {
            State = MarbleState.Waiting;
            Body.position = position;
            transform.position = new Vector3(position.x, position.y, transform.position.z);
            Body.linearVelocity = Vector2.zero;
            Body.angularVelocity = 0f;
        }
    }
}
