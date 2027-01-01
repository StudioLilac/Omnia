using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Puzzle {
    public class Gate : MonoBehaviour, IReceiver {
        [TypeFilter(typeof(ReceiverBehaviour))]
        [SerializeField] private SerializableType behaviour;
        [SerializeField] private GateType gateType = GateType.Horizontal;
        [SerializeField] private List<InterfaceReference<ISignal>> signals;
        [SerializeField] private List<SpriteRenderer> gears;
        [SerializeField] private float moveDistance = 3.0f;
        [SerializeField] private float moveDuration = 0.5f;
        [SerializeField] private AnimationCurve easeCurve;
        [SerializeField] private PuzzleAssets symbols;
        private Rigidbody2D rb;
#nullable enable
        public enum GateType { Horizontal, Vertical }
        public ReceiverBehaviour ReceiverBehaviour => ReceiverBehaviour.Parse(behaviour);
        public List<ISignal> SignalList { get; set; } = new();
        private Vector3 StartPos { get; set; }
        private Vector3 TargetPos => StartPos + ((gateType == GateType.Horizontal) ? Vector3.right : Vector3.up) * moveDistance;
        private bool isSliding = false;
        private bool desiredOpenState = false; // Desired state, used in case signal switches while gate is moving.
        private static readonly WaitForFixedUpdate NextPhysicsStep = new();

        void Awake() {
            SignalList = signals?.Unbox() ?? new();
        }

        private void Start() {
            rb = GetComponent<Rigidbody2D>();
            StartPos = rb.position;
            Redraw();

            List<float> gearInitial = CalculateFinalPosition(false);
            for (int i = 0; i < gears.Count; i++) {
                gears[i].transform.rotation = Quaternion.Euler(0, 0, gearInitial[i]);
            }
        }

        private void OnEnable() {
            foreach (ISignal signal in SignalList) {
                signal.SignalEvent += SignalReceived;
            }
        }

        private void OnDisable() {
            foreach (ISignal signal in SignalList) {
                signal.SignalEvent -= SignalReceived;
            }
        }

        private void Redraw() {
            for (int i = 0; i < gears.Count; i++) {
                if (i < SignalList.Count) {
                    PuzzleSymbol symbol = gears[i].GetComponent<PuzzleSymbol>();
                    symbol.SetColor(SignalList[i].SignalColor.Color);
                    symbol.SetSymbol(SignalList[i].SignalColor.GetSymbol(symbols));
                }
            }
        }

        private void SignalReceived(ISignal signal) {
            bool newState = ReceiverBehaviour.Accept(SignalList);
            if (newState == desiredOpenState) return;
            desiredOpenState = newState;

            if (!isSliding) {
                StartCoroutine(SlideToState(desiredOpenState));
            }
        }

        private IEnumerator SlideToState(bool open) {
            isSliding = true;
            yield return NextPhysicsStep;

            Vector2 initialPos = rb.position;
            Vector2 finalPos = open ? TargetPos : StartPos;

            List<float> initialRotations = gears.Select(it => it.transform.rotation.z).ToList();
            List<float> finalRotations = CalculateFinalPosition(open);
            float timer = 0f;

            do {
                timer += Time.fixedDeltaTime;
                float easedT = timer >= moveDuration ? 1f : easeCurve.Evaluate(timer / moveDuration);
                rb.MovePosition(Vector2.Lerp(initialPos, finalPos, easedT));

                for (int i = 0; i < gears.Count; i++) {
                    float angle = Mathf.Lerp(initialRotations[i], finalRotations[i], easedT); // Move gears
                    gears[i].transform.rotation = Quaternion.Euler(0, 0, angle);
                }

                yield return NextPhysicsStep;
            } while (timer < moveDuration);

            isSliding = false;

            if (desiredOpenState != open) {
                StartCoroutine(SlideToState(desiredOpenState));
            }
        }

        private List<float> CalculateFinalPosition(bool movingRight) {
            float rotationAmount = 180f; // Between [0, 180] (no support for more than 360 degree turn for now)
            List<float> rotations = new();

            for (int i = 0; i < gears.Count; i++) {
                // Even indexed gears turn in the direction of gate movement
                float directionMultiplier = (i % 2 == 0) ? 1f : -1f;
                float gearRotation = movingRight ? rotationAmount : -rotationAmount;
                rotations.Add(gearRotation * directionMultiplier);
            }

            return rotations;
        }
    }
}
