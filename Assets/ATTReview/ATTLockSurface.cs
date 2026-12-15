using UnityEngine;
using NullSpace.Puzzles;

namespace ATT {
    // PlayerMotor reads accumulated travel on the same object as its ground collider.
    public sealed class ATTLockSurface : MonoBehaviour, IMovingSurface {
        public Vector3 Travel { get; private set; }
        public Vector3 Velocity { get; private set; }
        public void MoveTo(Transform platform,Vector3 p,float dt) {
            var delta=p-platform.localPosition;
            if(dt>0) Travel+=delta;
            Velocity=dt>0?delta/dt:Vector3.zero;
            platform.localPosition=p;
        }
        void OnEnable()=>MovingSurfaces.Register(this);
        void OnDisable()=>MovingSurfaces.Unregister(this);
    }
}
