using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ProgressiveSample
{
    internal sealed partial class OreDepositArt
    {
        private static readonly Mesh[] ExtractionParts = new Mesh[5];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetExtractionParts()
        {
            foreach (Mesh mesh in ExtractionParts) if (mesh) Object.Destroy(mesh);
            Array.Clear(ExtractionParts, 0, ExtractionParts.Length);
        }

        internal static Transform ExtractionPart(Transform parent, int piece)
        {
            if (!_surface) MakeSurface();
            if (!ExtractionParts[piece])
            {
                var art = new OreDepositArt(3611 + piece);
                string label;
                if (piece == 0)
                {
                    art.ExtractionBed();
                    label = "Placă de ancorare cu trei contacte";
                }
                else if (piece == 1)
                {
                    art.ExtractionTripod();
                    label = "Cadru optic cu răcire prismatică";
                }
                else
                {
                    int face = piece - 2;
                    art.CrystalDeposit(face + 1);
                    art.AddExposedMineral(ResourceType.Crystal, face + 1);
                    // A brass clamp at the cut face marks it as part of the optical instrument.
                    art.MarkerBox(new(0,.15f,-.57f), .68f,.18f,.24f, Alloy);
                    foreach (float x in new[] { -.26f, .26f })
                        art.MarkerBox(new(x,.29f,-.58f), .12f,.29f,.19f, Gold);
                    label = "Filon cu clemă optică " + (face + 1);
                }
                ExtractionParts[piece] = art.Bake(label);
            }
            return Render(parent, ExtractionParts[piece], parent.gameObject.layer);
        }

        private void ExtractionBed()
        {
            MarkerStock(Vector3.up*.03f, Vector3.up*.23f, 1.15f,1.15f,Slate,12);
            MarkerStock(Vector3.up*.23f, Vector3.up*.32f, .81f,.81f,Alloy,12);
            for (int i = 0; i < 3; i++)
            {
                Vector3 ray = Quaternion.Euler(0, i*120f+60f, 0) * Vector3.forward;
                Vector3 basePoint = ray * 1.05f;
                MarkerStock(basePoint + Vector3.up*.06f, basePoint + Vector3.up*.29f,.43f,.43f,Quartz,6);
                MarkerStock(basePoint + Vector3.up*.29f, basePoint + Vector3.up*.38f,.25f,.25f,Gold,8);
                MarkerStock(ray*.57f+Vector3.up*.26f, ray*.98f+Vector3.up*.29f,.07f,.07f,Ice,5);
            }
        }

        private void ExtractionTripod()
        {
            MarkerStock(Vector3.up*.32f, Vector3.up*2.35f,.31f,.31f,Alloy,10);
            for (int i = 0; i < 3; i++)
            {
                Vector3 ray = Quaternion.Euler(0, i*120f+60f, 0) * Vector3.forward;
                Vector3 foot = ray*1.05f + Vector3.up*.36f;
                Vector3 knee = ray*.94f + Vector3.up*1.35f;
                Vector3 seat = ray*.43f + Vector3.up*2.27f;
                MarkerStock(foot, knee,.19f,.15f,Alloy,6);
                MarkerStock(knee, seat,.23f,.16f,Quartz,6);
                MarkerStock(knee+ray*.15f, seat+ray*.09f,.065f,.065f,Ice,6);
                MarkerStock(foot-ray*.31f, Vector3.Lerp(knee, seat,.48f),.085f,.085f,Gold,7);
                Prism(ray*.4f+Vector3.up*.64f, ray*.14f+Vector3.up*.89f,.17f,Slate,Violet,Ice,5);
            }
            MarkerStock(Vector3.up*2.20f, Vector3.up*2.34f,.78f,.78f,Alloy,12);
            MarkerStock(Vector3.up*2.34f, Vector3.up*2.43f,.70f,.70f,Violet,12);
            MarkerStock(Vector3.up*2.43f, Vector3.up*2.70f,.42f,.42f,Alloy,10);
        }
    }
}
