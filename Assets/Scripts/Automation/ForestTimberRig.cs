using UnityEngine;

namespace ProgressiveSample
{
    // The logical drone keeps flying its regular trip while the visual finishes the accepted handoff.
    internal sealed class ForestTimberRig
    {
        private readonly Transform _body, _held, _falling, _leftJaw, _rightJaw;
        private Vector3 _begin, _dock, _throat;
        private Quaternion _heading;
        private float _elapsed = -1;
        private float _approach;
        private float _grip;
        private const float FallSeconds = .44f;
        private const float ExitSeconds = .32f;

        internal ForestTimberRig(Transform body, Transform held, Transform leftJaw, Transform rightJaw)
        {
            _body = body;
            _held = held;
            _leftJaw = leftJaw;
            _rightJaw = rightJaw;
            _falling = ForestMachineArt.Timber("Buștean în cădere", body.parent, 1.30f,.46f);
            _falling.gameObject.SetActive(false);
        }

        internal float DropProgress => _elapsed < 0 ? -1 : (_elapsed - _approach) / FallSeconds;

        internal void Show(bool visible) => _falling.gameObject.SetActive(visible && _elapsed >= 0 && DropProgress < 1);

        internal void Release(Vector3 throat)
        {
            _throat = throat;
            _begin = _body.position;
            _heading = _body.rotation;
            _dock = throat + new Vector3(0f,1.71f,.49f);
            _approach = Mathf.Clamp(Vector3.Distance(_begin,_dock) / 8f, .14f,.55f);
            _elapsed = 0;
            _falling.position = _held.position;
            _falling.rotation = _held.rotation;
            _falling.gameObject.SetActive(true);
        }

        internal void Animate(float deltaTime)
        {
            bool holding = _held.gameObject.activeSelf;
            if (_elapsed >= 0)
            {
                _elapsed += deltaTime;
                var drone = _body.parent;
                float phase = DropProgress;
                Vector3 bob = _body.localPosition;
                if (phase < 0)
                {
                    float approach = Mathf.SmoothStep(0f,1f,_elapsed/_approach);
                    _body.SetPositionAndRotation(Vector3.Lerp(_begin,_dock,approach),_heading);
                    _falling.SetPositionAndRotation(_held.position,_held.rotation);
                    holding = true;
                }
                else
                {
                    float exit = Mathf.SmoothStep(0f,1f,Mathf.Max(0,_elapsed-_approach-FallSeconds*.62f)/ExitSeconds);
                    _body.SetPositionAndRotation(Vector3.Lerp(_dock,drone.TransformPoint(bob),exit),
                        Quaternion.Slerp(_heading,drone.rotation,exit));
                    if (phase < 1)
                    {
                        Vector3 release = _dock + _heading * _held.localPosition;
                        _falling.position = Vector3.Lerp(release,_throat,phase*phase);
                        _falling.rotation = _heading * _held.localRotation * Quaternion.Euler(12*phase,0,9*phase);
                    }
                    else if (_falling.gameObject.activeSelf) _falling.gameObject.SetActive(false);
                    if (exit >= 1 && phase >= 1) _elapsed = -1;
                }
            }
            _grip = Mathf.MoveTowards(_grip, holding ? 1f : 0f, deltaTime * 9f);
            float spread = Mathf.Lerp(33f,0f,_grip);
            _leftJaw.localRotation = Quaternion.Euler(0,0,-spread);
            _rightJaw.localRotation = Quaternion.Euler(0,0,spread);
        }
    }
}
