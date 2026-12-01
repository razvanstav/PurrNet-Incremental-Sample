using PurrNet;
using UnityEngine;

namespace ProgressiveSample
{
    // Everything mounts around the existing hopper. Stock, work cycles and purchases remain authoritative.
    internal sealed class BaseWorkshopArt : MonoBehaviour
    {
        private readonly Transform[] _flights = new Transform[7];
        private Transform _chips, _gauge, _press, _dial;
        private float _beltPhase, _pressTime, _shownFill;
        private PlayerUpgrades _upgrades;
        private static readonly Vector3 BeltStart = new(.35f,.48f,1.28f);
        private static readonly Vector3 BeltEnd = new(2.77f,1.87f,1.52f);

        internal static BaseWorkshopArt Build(Transform parent)
        {
            var root = new GameObject("Atelierul poienii").AddComponent<BaseWorkshopArt>();
            root.transform.SetParent(parent,false);
            RelayWorkshopArt.BaseShop(root.transform, out root._press, out root._dial);
            RelayWorkshopArt.Silo(root.transform, out root._chips, out root._gauge);
            RelayWorkshopArt.Conveyor(root.transform,BeltStart,BeltEnd,root._flights);
            return root;
        }

        internal void Drive(float fill, bool grinding, float rpm, float heat)
        {
            if (!_upgrades && InstanceHandler.TryGetInstance(out PlayerUpgrades available))
            {
                _upgrades = available;
                _upgrades.UpgradePurchased += StartPress;
            }
            float dt = Time.deltaTime;
            _shownFill = Mathf.MoveTowards(_shownFill,fill,dt*1.6f);
            _chips.localScale = new Vector3(1,.018f+1.47f*_shownFill,1);
            _gauge.localPosition = new Vector3(3.14f,.38f+1.55f*_shownFill,.45f);
            _dial.localRotation = Quaternion.Euler(0,0,Mathf.Lerp(-65f,65f,heat));
            if (grinding)
                _beltPhase = Mathf.Repeat(_beltPhase + dt * Mathf.Clamp(rpm/370f,.18f,1.3f),1f);
            for (int i=0;i<_flights.Length;i++)
            {
                float t = Mathf.Repeat(_beltPhase + i/(float)_flights.Length,1);
                _flights[i].localPosition = Vector3.Lerp(BeltStart,BeltEnd,t);
            }
            _pressTime = Mathf.Max(0,_pressTime-dt);
            float strike = _pressTime > 0 ? Mathf.Sin(_pressTime*Mathf.PI/1.1f) : 0;
            _press.localPosition = new Vector3(-2.77f,1.12f-.22f*strike,1.13f);
        }

        private void StartPress() => _pressTime = 1.1f;
        private void OnDestroy()
        {
            if (_upgrades) _upgrades.UpgradePurchased -= StartPress;
        }
    }

    internal sealed partial class RelayWorkshopArt
    {
        internal static void BaseShop(Transform root, out Transform press, out Transform dial)
        {
            Cast(root,"Atelier de service",ResourceType.Wood,new(-3.05f,0,1.48f),a =>
            {
                var timber = MaterialPalette.Get(new Color(.45f,.28f,.14f),.27f,.04f);
                var end = MaterialPalette.Get(new Color(.71f,.49f,.26f),.30f,.05f);
                a.Box(a._iron,new(0,.085f,0),new(2.87f,.17f,1.97f));
                for(int i=0;i<8;i++)
                    a.Box(i%3==0?end:timber,new(-1.22f+.35f*i,.18f,-.02f),new(.333f,.10f,1.84f));
                for(int side=-1;side<=1;side+=2)
                {
                    a.Box(a._iron,new(side*1.23f,.84f,.72f),new(.17f,1.40f,.17f));
                    a.Box(a._accent,new(side*1.23f,1.08f,-.73f),new(.14f,1.78f,.14f));
                    a.Beam(a._accent,new(side*1.23f,1.43f,-.69f),new(side*.82f,1.96f,-.69f),.10f,.12f);
                    a.Box(a._steel,new(side*1.23f,.26f,-.73f),new(.25f,.14f,.27f));
                }
                for(int i=0;i<8;i++)
                    a.Box(i%3==0?end:timber,new(-1.08f+i*.31f,.96f,.78f),new(.29f,1.40f,.09f));
                // Open roof at the front keeps the vice and bench visible from an elevated camera.
                a.Beam(a._iron,new(-1.42f,2.01f,-.73f),new(1.42f,2.01f,-.73f),.13f,.13f);
                a.Box(a._accent,new(0,1.97f,-.70f),new(2.91f,.13f,.21f));
                for(int i=0;i<5;i++)
                {
                    float x = -1.16f+.58f*i;
                    a.Beam(i%2==0?a._deck:a._iron,new(x,1.65f,.91f),new(x,1.96f,.06f),.60f,.10f);
                }
                a.Box(a._deck,new(0,.69f,-.22f),new(2.37f,.17f,.82f));
                a.Box(end,new(0,.81f,-.22f),new(2.41f,.10f,.83f));
                a.Box(a._accent,new(-.74f,.46f,-.25f),new(.62f,.48f,.65f));
                for(int row=0;row<3;row++)
                    a.Box(a._iron,new(-.74f,.35f+row*.12f,-.59f),new(.28f,.038f,.04f));
                a.Box(a._steel,new(.82f,.47f,-.22f),new(.10f,.53f,.69f));
                a.Box(a._iron,new(.46f,1.10f,-.31f),new(.105f,.48f,.11f));
                a.Box(a._accent,new(.33f,1.31f,-.31f),new(.36f,.11f,.17f));
                for(int i=0;i<3;i++)
                {
                    Vector3 grip = new(-.85f+.37f*i,1.04f,.69f);
                    a.Beam(a._steel,grip,grip+new Vector3(.045f,.32f,0),.052f,.05f);
                    a.Cylinder(a._steel,grip+new Vector3(.04f,.34f,.03f),grip+new Vector3(.04f,.34f,-.02f),.10f,true);
                }
                a.Cylinder(a._iron,new(-.09f,1.44f,-.52f),new(-.09f,1.68f,-.52f),.17f);
                a.Cylinder(Brass,new(-.09f,1.40f,-.52f),new(-.09f,1.49f,-.52f),.25f);
                a.Beam(a._iron,new(-.09f,1.69f,-.52f),new(-.09f,1.89f,.10f),.05f,.06f);
            });
            press = Cast(root,"Mandrină de atelier",ResourceType.Wood,new(-2.77f,1.12f,1.13f),a =>
            {
                a.Cylinder(a._steel,Vector3.zero,Vector3.up*.19f,.065f);
                a.Cylinder(a._iron,Vector3.down*.12f,Vector3.zero,.11f);
                a.Cylinder(Brass,Vector3.down*.18f,Vector3.down*.10f,.038f);
            });
            Cast(root,"Manometru de temperatură",ResourceType.Wood,new(.57f,.72f,-1.69f),a =>
            {
                a.Box(a._iron,new(0,0,.20f),new(.39f,.35f,.48f));
                a.Cylinder(a._iron,Vector3.forward*.07f,Vector3.back*.05f,.30f);
                a.Cylinder(a._cream,Vector3.back*.06f,Vector3.back*.08f,.245f);
                for(int i=-2;i<=2;i++)
                {
                    var q = Quaternion.Euler(0,0,i*27f);
                    a.Beam(i== -2 ? a._accent:a._iron,q*(Vector3.up*.16f)+Vector3.back*.088f,
                        q*(Vector3.up*.214f)+Vector3.back*.088f,.024f,.018f);
                }
            });
            dial = Cast(root,"Acul manometrului",ResourceType.Wood,new(.57f,.72f,-1.80f),a =>
            {
                a.Beam(a._iron,Vector3.down*.040f,Vector3.up*.21f,.031f,.029f);
                a.Cylinder(a._accent,Vector3.zero,Vector3.back*.03f,.06f);
            });
        }

        internal static void Silo(Transform root, out Transform contents, out Transform gauge)
        {
            Vector3 center = new(3.17f,0,1.52f);
            Cast(root,"Siloz cu fereastră",ResourceType.Wood,center,a =>
            {
                a.Casting(a._iron,Vector3.zero,new(1.02f,.30f,.99f));
                a.Cylinder(a._deck,Vector3.up*.17f,Vector3.up*.32f,1.01f);
                a.Cylinder(a._accent,Vector3.up*.27f,Vector3.up*.41f,1.01f,true);
                for(int i=0;i<9;i++)
                {
                    float theta = i*40f;
                    Vector3 radial=Quaternion.Euler(0,theta,0)*Vector3.forward;
                    if(i!=4 && i!=5) a.Box(i%2==0?a._accent:a._deck,radial*.88f+Vector3.up*1.20f,new(.65f,1.63f,.11f),theta);
                    Vector3 post = Quaternion.Euler(0,theta+20f,0)*Vector3.forward*.96f;
                    a.Box(a._iron,post+Vector3.up*1.19f,new(.11f,1.78f,.12f),theta+20f);
                    a.Box(a._steel,post+Vector3.up*1.91f,new(.15f,.14f,.15f),theta+20f);
                }
                a.Cylinder(a._iron,Vector3.up*1.93f,Vector3.up*2.08f,1.05f,true);
                a.Cylinder(a._accent,Vector3.up*2.04f,Vector3.up*2.15f,1.01f,true);
                a.Casting(a._deck,Vector3.up*2.14f,new(.93f,.38f,.93f));
                a.Cylinder(a._accent,Vector3.up*2.34f,Vector3.up*2.47f,.52f,true);
                a.Box(a._iron,new(-.03f,1.11f,-1.03f),new(.10f,1.72f,.08f));
                for(int i=0;i<=5;i++)
                    a.Box(a._cream,new(.09f,.38f+i*.31f,-1.06f),new(.14f,.027f,.035f));
            });
            contents = Cast(root,"Nivelul silozului",ResourceType.Wood,center+Vector3.up*.34f,a =>
            {
                var chips = MaterialPalette.Get(new Color(.69f,.46f,.23f),.28f);
                a.Cylinder(chips,Vector3.zero,Vector3.up,.84f);
                for(int i=0;i<7;i++)
                {
                    Vector3 offset = Quaternion.Euler(0,i*51f,0)*Vector3.forward*.57f;
                    a.Box(i%2==0?Brass:chips,offset+Vector3.up*.98f,new(.38f,.095f,.18f),i*37f);
                }
            });
            gauge = Cast(root,"Indicator mecanic de umplere",ResourceType.Wood,new(3.14f,.38f,.45f),a =>
                a.Box(Power,Vector3.zero,new(.25f,.105f,.09f)));
        }

        internal static void Conveyor(Transform root, Vector3 start, Vector3 end, Transform[] flights)
        {
            Cast(root,"Transportor cu lanț",ResourceType.Wood,Vector3.zero,a =>
            {
                a.Beam(Rubber,start-Vector3.up*.12f,end-Vector3.up*.12f,.09f,.54f);
                for(int side=-1;side<=1;side+=2)
                {
                    Vector3 edge = Vector3.forward*(.32f*side);
                    a.Beam(a._iron,start+edge,end+edge,.11f,.10f);
                    a.Beam(a._accent,start+edge+Vector3.up*.08f,end+edge+Vector3.up*.08f,.14f,.075f);
                    Vector3 middle = Vector3.Lerp(start,end,.6f)+edge;
                    a.Beam(a._steel,new(middle.x,.08f,middle.z),middle,.13f,.12f);
                }
            });
            for(int i=0;i<flights.Length;i++)
                flights[i]=Cast(root,"Traversă transportoare",ResourceType.Wood,Vector3.Lerp(start,end,i/(float)flights.Length),
                    a=>a.Box(a._steel,Vector3.zero,new(.065f,.08f,.56f)));
        }
    }
}
