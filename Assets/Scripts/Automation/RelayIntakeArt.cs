using UnityEngine;

namespace ProgressiveSample
{
    // Field and industrial receivers use the same physical aperture. The ledger continues to use the site origin.
    internal sealed class RelayIntakeArt
    {
        private readonly Transform _root, _base, _leftJaw, _rightJaw, _roller, _hood;
        private float _activeUntil, _aperture, _rollerAngle, _bite;
        internal Vector3 Mouth => _root.TransformPoint(new Vector3(0, .85f, -.34f));
        internal Vector3 Beacon => _root.TransformPoint(new Vector3(0, 1.64f, .97f));

        internal RelayIntakeArt(Transform parent, ResourceType type)
        {
            _root = new GameObject("Admisie de extracție").transform;
            _root.SetParent(parent, false);
            _root.localScale = Vector3.one * (type == ResourceType.Wood ? 1.22f : .89f);
            _base = RelayWorkshopArt.IntakeBase(_root, type);
            _roller = RelayWorkshopArt.IntakeRoller(_root, type);
            _hood = RelayWorkshopArt.IntakeHood(_root, type);
            _leftJaw = RelayWorkshopArt.IntakeJaw(_root, type, -1);
            _rightJaw = RelayWorkshopArt.IntakeJaw(_root, type, 1);
        }

        internal void CaptureCargo() => _activeUntil = Time.time + 1.5f;

        internal void FeedCargo()
        {
            _bite = 1f;
            _activeUntil = Mathf.Max(_activeUntil, Time.time + .32f);
        }

        internal void Mount(float t)
        {
            float bottom = Mathf.SmoothStep(0f, 1f, t / .32f);
            float carriage = Mathf.SmoothStep(0f, 1f, (t - .22f) / .48f);
            float head = Mathf.SmoothStep(0f, 1f, (t - .56f) / .44f);
            _base.localScale = new Vector3(1, Mathf.Max(.015f, bottom), 1);
            _roller.localScale = Vector3.one * Mathf.Max(.001f, carriage);
            _hood.localScale = new Vector3(1, Mathf.Max(.001f, head), 1);
            _leftJaw.localScale = Vector3.one * Mathf.Max(.001f, carriage);
            _rightJaw.localScale = _leftJaw.localScale;
            PoseJaws(1f - carriage);
        }

        internal void Tick(float dt)
        {
            float target = Time.time < _activeUntil ? 1f : 0f;
            if (target == 0f && _aperture == 0f) return;
            _aperture = Mathf.MoveTowards(_aperture, target, dt * (target > 0 ? 5.5f : 2.4f));
            float speed = WorkshopUI.ReducedMotion ? 85f : 260f;
            _bite = Mathf.MoveTowards(_bite, 0f, dt / .30f);
            float grip = Mathf.Sin(_bite * Mathf.PI);
            _rollerAngle = Mathf.Repeat(_rollerAngle + dt * speed * _aperture * (1f + .5f * grip), 360f);
            _roller.localRotation = Quaternion.Euler(_rollerAngle, 0, 0);
            PoseJaws(_aperture * (1f - .54f * grip));
        }

        private void PoseJaws(float open)
        {
            float angle = open * (WorkshopUI.ReducedMotion ? 13f : 32f);
            _leftJaw.localRotation = Quaternion.Euler(0, 0, angle);
            _rightJaw.localRotation = Quaternion.Euler(0, 0, -angle);
        }
    }

    internal sealed partial class RelayWorkshopArt
    {
        private static Material Power => MaterialPalette.Get(new Color(.21f,.85f,.88f), .55f,.20f,new Color(.12f,.58f,.65f));
        private static Material Rubber => MaterialPalette.Get(new Color(.065f,.082f,.08f),.21f,.05f);
        private static Material Brass => MaterialPalette.Get(new Color(.89f,.63f,.25f),.58f,.44f);

        private void Beam(Material mat, Vector3 start, Vector3 end, float width, float depth)
        {
            Vector3 axis = end - start;
            var flat = Matrix4x4.TRS(Vector3.down * .5f, Quaternion.Euler(0,45,0), Vector3.one);
            Add(mat, _box, Matrix4x4.TRS((start + end)*.5f, Quaternion.FromToRotation(Vector3.up,axis),
                new Vector3(width,axis.magnitude,depth)) * flat);
        }

        private void Casting(Material mat, Vector3 foot, Vector3 size)
        {
            Add(mat, ProceduralMeshKit.GetChassisMesh(), Matrix4x4.TRS(foot, Quaternion.identity, size));
        }

        internal static Transform IntakeBase(Transform root, ResourceType type) =>
            Cast(root, "Tren de recepție", type, Vector3.zero, a =>
            {
                a.Casting(a._iron,new(0,.01f,0),new(1.48f,.34f,1.31f));
                a.Casting(a._deck,new(0,.21f,0),new(1.42f,.14f,1.23f));
                a.Box(Rubber,new(0,.32f,-.21f),new(1.6f,.2f,1.87f));
                for (int i = 0; i < 5; i++)
                    a.Box(a._steel,new(0,.438f,-1.03f + i*.27f),new(1.43f,.045f,.055f));
                for (int side = -1; side <= 1; side += 2)
                {
                    float x=side*1.03f;
                    a.Casting(a._accent,new(x,.13f,-.10f),new(.40f,.54f,.98f));
                    a.Beam(a._iron,new(x,.38f,-.94f),new(x,.91f,.64f),.33f,.25f);
                    a.Beam(a._accent,new(x,.5f,-.92f),new(x,1.02f,.60f),.30f,.13f);
                    a.Cylinder(a._steel,new(x,.69f,-.34f),new(x+side*.24f,.69f,-.34f),.24f);
                    a.Cylinder(Brass,new(x,.69f,-.34f),new(x+side*.28f,.69f,-.34f),.13f);
                    for (int k = 0; k < 3; k++)
                        a.Box(Rubber,new(x,.58f,-.67f + k*.15f),new(.30f,.058f,.072f),side*15f);
                }
            });

        internal static Transform IntakeRoller(Transform root, ResourceType type) =>
            Cast(root,"Tambur de admisie",type,new(0,.69f,-.34f),a =>
            {
                a.Cylinder(Rubber, new(-.93f,0,0), new(.93f,0,0), .245f);
                for (int i=0;i<7;i++)
                {
                    float x=-.85f+i*.245f;
                    a.Cylinder(i%2==0 ? a._steel : Power,new(x,0,0),new(x+.16f,0,0),.26f);
                }
                for(int i=0;i<4;i++)
                {
                    float angle = i*Mathf.PI/2f;
                    var bar = new Vector3(0, Mathf.Cos(angle)*.262f, Mathf.Sin(angle)*.262f);
                    a.Box(a._iron,bar,new(1.64f,.048f,.048f));
                }
            });

        internal static Transform IntakeJaw(Transform root, ResourceType type, int side) =>
            Cast(root,side<0?"Gheară de ghidare stânga":"Gheară de ghidare dreapta",type,new(side*1.02f,.58f,.42f),a =>
            {
                Vector3 shoulder = new(0,.15f,0), elbow = new(side*.28f,.88f,.09f), wrist = new(-side*.16f,1.40f,-.18f);
                a.Beam(a._accent,shoulder,elbow,.35f,.31f);
                a.Beam(a._iron,elbow,wrist,.32f,.22f);
                a.Beam(a._accent,elbow,wrist + Vector3.up*.045f,.22f,.25f);
                a.Beam(a._steel,wrist,new(-side*.43f,1.16f,-.28f),.14f,.22f);
                a.Cylinder(a._steel,new Vector3(-side*.17f,.12f,-.07f),elbow-new Vector3(side*.12f,.18f,.10f),.077f);
                foreach (var pivot in new[] {shoulder,elbow,wrist})
                {
                    a.Cylinder(Rubber,pivot+Vector3.back*.22f,pivot+Vector3.forward*.18f,.19f);
                    a.Cylinder(Brass,pivot+Vector3.back*.24f,pivot+Vector3.back*.20f,.12f);
                }
            });

        internal static Transform IntakeHood(Transform root, ResourceType type) =>
            Cast(root,"Colector și baliză",type,new(0,0,0),a =>
            {
                a.Box(a._iron,new(0,.68f,.88f),new(1.58f,.81f,.42f));
                a.Box(a._accent,new(0,1.10f,.88f),new(1.66f,.11f,.48f));
                for (int i = -2; i <= 2; i++)
                    a.Box(Power,new(i*.25f,.76f,.655f),new(.10f,.40f,.045f));
                a.Cylinder(a._steel,new(0,1.13f,.97f),new(0,1.48f,.97f),.11f);
                a.Cylinder(Power,new(0,1.42f,.97f),new(0,1.68f,.97f),.13f);
            });
    }
}
