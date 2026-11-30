using System.Collections.Generic;
using PurrNet;
using UnityEngine;

namespace ProgressiveSample
{
    public class PlayerSkinSelector : NetworkIdentity
    {
        [SerializeField] private List<GameObject> _skins = new();
        private GameObject _pilot;
        
        protected override void OnSpawned()
        {
            if (_skins.Count == 0 || !owner.HasValue)
                return;
            
            for (var i = 0; i < _skins.Count; i++)
            {
                var skin = _skins[i];
                if (skin)
                    skin.SetActive(false);
                else
                {
                    _skins.RemoveAt(i);
                    i--;
                }
            }
            
            if (_skins.Count == 0) return;
            var original = _skins[(int)(owner.Value.id % (ulong)_skins.Count)];
            if (ForestArtStyle.Detailed && _pilot == null)
                _pilot = ForestPilotArt.Build(original.transform.parent);
            if (_pilot != null) _pilot.SetActive(ForestArtStyle.Detailed);
            original.SetActive(_pilot == null || !_pilot.activeSelf);
            GetComponent<GhostTrailEffect>()?.RefreshRenderers();
        }
    }
}
