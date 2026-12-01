using UnityEngine;

namespace ProgressiveSample
{
    // Motions sample the same cycle as the recipe so a restored machine resumes the appropriate pose.
    internal sealed class WorkshopProcessArt
    {
        private readonly ResourceType _type;
        private readonly Transform _tool, _work;
        private readonly Transform _spool;
        private readonly Transform _casting, _ingot;
        private readonly Transform _chargingCell, _dielectric, _chargedCell;
        internal Vector3? CastingPosition => _casting ? _casting.position : (Vector3?)null;
        internal Vector3? ChargingPosition => _chargingCell ? _chargingCell.position : (Vector3?)null;
        private readonly Vector3 _toolHome, _workHome;
        private float _lastPhase = -1;

        internal WorkshopProcessArt(Transform parent, ResourceType type, Transform compactSocket = null)
        {
            _type = type;
            if (compactSocket) _work = compactSocket;
            else (_tool, _work) = RelayWorkshopArt.ProcessTools(parent,type);
            if (type == ResourceType.Copper)
            {
                _spool = RelayWorkshopArt.CopperSpool(_tool, Vector3.zero);
                _spool.gameObject.SetActive(false);
            }
            else if (type == ResourceType.Gold)
            {
                _casting = RelayWorkshopArt.GoldIngot(parent, new Vector3(-2.37f, .727f, -.61f));
                _casting.name = "Lingou în matriță";
                _casting.gameObject.SetActive(false);
                _ingot = RelayWorkshopArt.GoldIngot(parent, new Vector3(-1.45f, .727f, -.61f));
                _ingot.gameObject.SetActive(false);
            }
            else if (type == ResourceType.Crystal)
            {
                _chargingCell = RelayWorkshopArt.CapacitorShell(_work, Vector3.zero);
                _chargingCell.name = "Condensator la încărcare";
                _dielectric = RelayWorkshopArt.CapacitorCore(_chargingCell);
                var shelf = _work.localPosition + (compactSocket ? Vector3.right : Vector3.left) * .79f;
                var tray = RelayWorkshopArt.CapacitorTray(parent, shelf);
                _chargedCell = RelayWorkshopArt.CapacitorShell(tray, Vector3.zero);
                _chargedCell.name = "Condensator încărcat";
                RelayWorkshopArt.CapacitorCore(_chargedCell);
                _chargedCell.gameObject.SetActive(false);
            }
            if (_tool) _toolHome = _tool.localPosition;
            _workHome = _work.localPosition;
        }

        internal void Tick(EconomyManager economy)
        {
            if (!economy) return;
            float phase = 0;
            if (_type == ResourceType.Copper)
            {
                var forge = AlloyRefineryController.Instance;
                bool winding = EconomyManager.RoutesToCopperForge(_type) && forge && forge.IsForgingCoils &&
                    economy.CopperCoils < int.MaxValue && economy.CopperOre >= AlloyRefineryController.CopperPerCoil;
                bool extracting = economy.CopperExtractorBuilt && economy.CopperCoils < int.MaxValue;
                if (extracting)
                    phase = Mathf.Clamp01((float)(economy.CaptureGoldIndustry().extractorOre / AlloyRefineryController.CopperPerCoil));
                else if (winding) phase = forge.SmeltProgressNormalized;
                bool hasWire = winding || extracting || economy.CopperCoils > 0;
                if (_spool.gameObject.activeSelf != hasWire) _spool.gameObject.SetActive(hasWire);
            }
            else if (_type == ResourceType.Gold)
            {
                bool stock = economy.GoldIngots > 0;
                if (_ingot.gameObject.activeSelf != stock) _ingot.gameObject.SetActive(stock);
                if (EconomyManager.RoutesToGoldMint(_type) && economy.GoldIngots < int.MaxValue && economy.GoldOre >= EconomyManager.GoldPerIngot)
                    phase = Mathf.Clamp01((float)(economy.CaptureGoldIndustry().mintSeconds / EconomyManager.IngotSeconds));
            }
            else if (_type == ResourceType.Crystal)
            {
                bool stock = economy.PhotonicCapacitors > 0;
                if (_chargedCell.gameObject.activeSelf != stock) _chargedCell.gameObject.SetActive(stock);
                if (economy.IsChargingCapacitor) phase = economy.CapacitorCharge;
            }
            if (Mathf.Approximately(phase,_lastPhase)) return;
            _lastPhase = phase;
            float stroke = Mathf.Sin(phase*Mathf.PI);
            switch (_type)
            {
                case ResourceType.Copper:
                    _tool.localRotation = WorkshopUI.ReducedMotion ? Quaternion.identity : Quaternion.Euler(720f*phase,0,0);
                    _work.localPosition = WorkshopUI.ReducedMotion ? _workHome : _workHome + Vector3.right*(.42f * stroke);
                    break;
                case ResourceType.Gold:
                    float pour = Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.15f,.56f,phase)) *
                        (1 - Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.70f,.97f,phase)));
                    _tool.localRotation = Quaternion.Euler(WorkshopUI.ReducedMotion ? 0f : -46f * pour, 0, 0);
                    _work.localScale = new Vector3(.66f*pour, pour, .66f*pour);
                    float fill = Mathf.InverseLerp(.22f, .86f, phase);
                    _casting.gameObject.SetActive(fill > 0);
                    _casting.localScale = new Vector3(1f, fill, 1f);
                    break;
                case ResourceType.Crystal:
                    if (_tool) _tool.localPosition = _toolHome - Vector3.up * (WorkshopUI.ReducedMotion ? 0f : .14f * stroke);
                    _dielectric.localScale = new Vector3(1f, phase, 1f);
                    break;
            }
        }
    }

    internal sealed partial class RelayWorkshopArt
    {
        internal static Transform CapacitorShell(Transform parent, Vector3 position) =>
            Cast(parent, "Armături de condensator", ResourceType.Crystal, position, a =>
            {
                foreach (float y in new[] { .04f, .38f })
                {
                    a.Cylinder(a._iron, new(0, y - .035f, 0), new(0, y + .035f, 0), .25f, true);
                    a.Cylinder(Brass, new(0, y, 0), new(0, y + .035f, 0), .28f, true);
                }
                for (int i = 0; i < 3; i++)
                {
                    Vector3 pin = Quaternion.Euler(0, i * 120f, 0) * Vector3.forward * .205f;
                    a.Cylinder(a._steel, pin + Vector3.up * .05f, pin + Vector3.up * .36f, .022f);
                }
                a.Cylinder(Brass, new(0,.40f,0), new(0,.46f,0), .071f);
            });

        internal static Transform CapacitorCore(Transform shell) =>
            Cast(shell, "Dielectric luminos", ResourceType.Crystal, Vector3.up * .075f, a =>
            {
                var violet = MaterialPalette.Get(new Color32(190, 149, 255, 255), .66f, .2f, new Color(.52f, .25f, .90f));
                a.Add(violet, ProceduralMeshKit.GetCrystalMesh(), Matrix4x4.Scale(new Vector3(.74f, .355f, .74f)));
            });

        internal static Transform CapacitorTray(Transform parent, Vector3 position) =>
            Cast(parent, "Suport de ieșire", ResourceType.Crystal, position, a =>
            {
                a.Box(a._iron, Vector3.down * .07f, new(.68f, .14f, .62f));
                a.Beam(a._steel, new(0,-.12f,0), new(.02f,-.89f,.15f), .12f, .13f);
            });

        internal static Transform FurnaceBody(Transform parent)
        {
            Cast(parent, "Cuptor cu cămășuire", ResourceType.Copper, Vector3.zero, a =>
            {
                var brick = MaterialPalette.Get(new Color(.54f, .29f, .17f), .18f);
                a.Casting(a._iron, Vector3.zero, new(.81f, .19f, .80f));
                for (int i = 0; i < 10; i++)
                {
                    float yaw = i * 36f;
                    if (i is 4 or 5 or 6) continue;
                    var compass = Quaternion.Euler(0, yaw, 0);
                    a.Box(brick, compass * new Vector3(0, .66f, .55f), new(.32f, .81f, .17f), yaw);
                    a.Box(a._accent, compass * new Vector3(0, 1.10f, .55f), new(.34f, .12f, .19f), yaw);
                }
                a.Cylinder(a._iron, new(-.46f, .43f, .48f), new(-.46f, 1.63f, .48f), .16f);
                a.Cylinder(a._steel, new(-.46f, 1.05f, .48f), new(-.46f, 1.18f, .48f), .19f);
                a.Cylinder(a._accent, new(-.46f, 1.58f, .48f), new(-.46f, 1.70f, .48f), .22f, true);
                a.Cylinder(a._iron, new(.49f, .54f, -.21f), new(.74f, .54f, -.21f), .32f, true);
                a.Cylinder(a._steel, new(.71f, .54f, -.21f), new(.76f, .54f, -.21f), .34f, true);
            });
            return Cast(parent, "Turbină de tiraj", ResourceType.Copper, new(.73f, .54f, -.21f), a =>
            {
                for (int i = 0; i < 5; i++)
                {
                    var tilt = Quaternion.Euler(i * 72f, 0, 0);
                    a.Beam(a._accent, tilt * new Vector3(0, .05f, -.02f),
                        tilt * new Vector3(0, .22f, .07f), .075f, .055f);
                }
                a.Cylinder(Brass, Vector3.left * .04f, Vector3.right * .08f, .09f);
            });
        }

        internal static (Transform, Transform) SawmillFixtures(Transform parent)
        {
            var wheel = Cast(parent, "Volant de transmisie", ResourceType.Wood, new(-1.48f, .83f, 1.36f), a =>
            {
                a.Cylinder(a._iron, Vector3.zero, Vector3.forward * .11f, .39f, true);
                a.Cylinder(Brass, Vector3.forward * .09f, Vector3.forward * .13f, .39f, true);
                for (int i = 0; i < 5; i++)
                {
                    var end = Quaternion.Euler(0, 0, i * 72f) * Vector3.up * .32f;
                    a.Beam(a._steel, Vector3.forward * .07f, end + Vector3.forward * .07f, .069f, .08f);
                }
                a.Cylinder(a._accent, Vector3.forward * .05f, Vector3.forward * .15f, .11f);
            });
            Cast(parent, "Suport de avans", ResourceType.Wood, new(.68f, .72f, .05f), a =>
            {
                a.Box(a._iron, new(0, .50f, .47f), new(.21f, 1.08f, .17f));
                a.Beam(a._accent, new(0, .98f, .48f), new(0, .98f, -.06f), .20f, .13f);
                a.Cylinder(a._steel, new(0, .79f, 0), new(0, .96f, 0), .07f);
            });
            var shoe = Cast(parent, "Rolă presoare", ResourceType.Wood, new(.68f, 1.57f, .05f), a =>
            {
                a.Box(a._accent, Vector3.zero, new(.33f, .10f, .40f));
                a.Cylinder(Rubber, new(0, -.09f, -.15f), new(0, -.09f, .15f), .12f);
                a.Cylinder(Brass, new(0, -.09f, -.19f), new(0, -.09f, -.15f), .07f);
            });
            return (wheel, shoe);
        }

        internal static void BucketWheel(Transform wheel)
        {
            Cast(wheel, "Cupe de extracție", ResourceType.Copper, Vector3.zero, a =>
            {
                for (int i = 0; i < 6; i++)
                {
                    float yaw = i * 60f;
                    var turn = Quaternion.Euler(0, yaw, 0);
                    a.Box(a._accent, turn * new Vector3(0, 0, .48f), new(.21f, .25f, .075f), yaw);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        a.Box(a._steel, turn * new Vector3(.055f, side * .11f, .44f),
                            new(.22f, .038f, .12f), yaw - 12f);
                    }
                    a.Box(Brass, turn * new Vector3(.14f, 0, .45f), new(.047f, .26f, .068f), yaw);
                }
            });
        }

        internal static Transform DrillWinch(Transform parent)
        {
            Cast(parent, "Scripeți și ghidaje", ResourceType.Gold, Vector3.zero, a =>
            {
                foreach (float x in new[] { -.41f, .41f })
                {
                    a.Beam(a._accent, new(x, 3.64f, -.16f), new(x, 3.83f, -.66f), .14f, .15f);
                    a.Cylinder(a._steel, new(x, 3.80f, -.63f), new(x, 3.63f, -.63f), .14f);
                }
                a.Cylinder(Rubber, new(0, 3.68f, -.82f), new(0, .87f, -.82f), .025f);
                a.Box(a._steel, new(0, .82f, -.80f), new(.12f, .12f, .19f));
            });
            return Cast(parent, "Tambur de cablu", ResourceType.Gold, new(0, 3.75f, -.62f), a =>
            {
                a.Cylinder(a._iron, Vector3.left * .35f, Vector3.right * .35f, .21f);
                for (int i = -3; i <= 3; i++)
                {
                    float x = i * .092f;
                    a.Cylinder(i % 2 == 0 ? a._steel : Rubber, new(x, 0, 0), new(x + .066f, 0, 0), .23f);
                }
                foreach (float x in new[] { -.39f, .36f })
                {
                    a.Cylinder(a._accent, new(x, 0, 0), new(x + .04f, 0, 0), .29f, true);
                    a.Box(Brass, new(x, 0, 0), new(.062f, .47f, .058f));
                }
            });
        }

        internal static (Transform,Transform) ProcessTools(Transform parent, ResourceType type)
        {
            if (type == ResourceType.Copper)
            {
                var winding = Cast(parent,"Volant de bobinat",type,new(-2.01f,1.04f,-.21f),a =>
                {
                    a.Cylinder(a._steel,new(-.74f,0,0),new(-.66f,0,0),.55f,true);
                    for(int i=0;i<4;i++)
                    {
                        float ang = i*Mathf.PI*.5f;
                        Vector3 end = new(-.73f,Mathf.Cos(ang)*.51f,Mathf.Sin(ang)*.51f);
                        a.Beam(Brass,new(-.73f,0,0),end,.078f,.09f);
                    }
                    for(int i=0;i<3;i++)
                    {
                        float ang = i*Mathf.PI*2/3f;
                        Vector3 offset = new(0,Mathf.Cos(ang)*.49f,Mathf.Sin(ang)*.49f);
                        a.Cylinder(a._iron,offset+Vector3.left*.48f,offset+Vector3.right*.48f,.026f);
                    }
                });
                var guide = Cast(parent,"Distribuitor de sârmă",type,new(-2.22f,.90f,-.78f),a =>
                {
                    a.Box(a._accent,Vector3.zero,new(.25f,.19f,.17f));
                    a.Cylinder(a._steel,new(0,0,0),new(0,.27f,.15f),.055f);
                    a.Cylinder(Brass,new(0,.27f,.14f),new(0,.27f,.24f),.11f,true);
                });
                return (winding,guide);
            }
            if (type == ResourceType.Gold)
            {
                var cup = Cast(parent,"Creuzet basculant",type,new(-2.34f,1.48f,.39f),a =>
                {
                    a.Cylinder(a._iron,new(0,-.12f,0),new(0,.17f,0),.43f,true);
                    a.Cylinder(Brass,new(0,.12f,0),new(0,.20f,0),.455f,true);
                    a.Cylinder(a._accent,new(0,.06f,0),new(0,.10f,0),.34f);
                    a.Beam(a._steel,new(0,.03f,-.3f),new(0,-.04f,-.69f),.21f,.09f);
                    a.Cylinder(a._steel,new(-.53f,0,0),new(-.38f,0,0),.10f);
                    a.Cylinder(a._steel,new(.38f,0,0),new(.53f,0,0),.10f);
                });
                var stream = Cast(parent,"Jet de turnare",type,new(-2.34f,.78f,-.54f),a =>
                {
                    var glow = MaterialPalette.Get(new Color(1f,.68f,.18f),.51f,.20f,new Color(1f,.43f,.04f));
                    a.Cylinder(glow,Vector3.zero,new(0,.37f,.12f),.078f);
                    a.Cylinder(glow,new(0,.37f,.12f),new(0,.57f,.36f),.071f);
                });
                stream.localScale = Vector3.zero;
                return (cup,stream);
            }
            var press = Cast(parent,"Piston fotonic",type,new(-2.03f,1.74f,-.36f),a =>
            {
                a.Cylinder(a._steel,Vector3.zero,Vector3.up*.29f,.13f);
                a.Cylinder(a._accent,Vector3.down*.11f,Vector3.zero,.36f);
                a.Cylinder(Power,Vector3.down*.15f,Vector3.down*.10f,.31f);
            });
            Cast(parent,"Portic fotonic",type,new(-2.03f,.64f,-.36f),a =>
            {
                foreach (float x in new[]{-.68f,.68f})
                {
                    a.Beam(a._iron,new(x,0,0),new(x,1.33f,0),.13f,.19f);
                    a.Box(a._accent,new(x,.13f,0),new(.25f,.26f,.26f));
                }
                a.Box(a._accent,new(0,1.37f,0),new(1.50f,.20f,.30f));
            });
            var optic = Cast(parent,"Prismă sub presă",type,new(-2.03f,1.03f,-.36f),a =>
            {
                a.Cylinder(a._steel, Vector3.down * .05f, Vector3.zero, .32f, true);
            });
            return (press,optic);
        }
    }
}
