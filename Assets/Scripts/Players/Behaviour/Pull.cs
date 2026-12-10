using UnityEngine;

namespace Players.Behaviour {
    public class Pull : IBehaviour {
        private readonly Player self;
        private float t;

        internal Vector2 Direction { get; private set; }

        private readonly Transform target;

        public Pull(Player self, Transform target) {
            this.self = self;
            this.target = target;
        }

        /* TODO: This will need another pass once player input is figured out! */
        public void OnEnter() {
            Direction = target.position - self.transform.position;
            t = Direction.magnitude / self.pullSpeed;
        }

        public void OnExit() {
            self.rb.linearVelocity = new Vector2(self.rb.linearVelocity.x, Mathf.Min(self.jumpSpeed, self.rb.linearVelocity.y));
        }

        public void OnTick() {
            self.rb.linearVelocity = Direction.normalized * self.pullSpeed;
        }

        public void OnUpdate() {
            var roll = Roll.If(self);
            if (roll != null) {
                self.UseBehaviour(roll);
                return;
            }

            t = Mathf.Max(0, t - Time.deltaTime);
            if (t != 0) return;

            self.UseBehaviour(new Fall(self));
        }
    }
}
