using System;
using UnityEngine;

namespace CardGame.UI
{
    public sealed class Battle25DLayout : MonoBehaviour
    {
        [Serializable]
        internal struct CellBinding
        {
            public Transform Anchor;
            public BoxCollider Target;
            public MeshRenderer Rim, LaneTerrain, RowTerrain;
            public Vector2 SurfaceSize;
        }

        [Serializable]
        private struct BossSurface
        {
            public Renderer Renderer;
            public Material Material;
        }

        [SerializeField] private Transform _cameraPose, _panorama;
        [SerializeField] private ParticleSystem _snow;
        [SerializeField, Min(.1f)] private float _minimumViewHeight = 5.05f;
        [SerializeField, Min(.1f)] private float _minimumViewWidth = 5.65f;
        [SerializeField] private CellBinding[] _playerCells, _enemyCells;
        [SerializeField] private BossSurface[] _bossSurfaces = Array.Empty<BossSurface>();
        [SerializeField] private bool _useWoodenCards;
        [SerializeField] private bool _pairedLanes;
        internal bool PairedLanes => _pairedLanes;
        [SerializeField] private bool _gridLanes;
        internal bool GridLanes => _gridLanes;
        [SerializeField] private bool _previewLampScoreEffect;

        private Material[] _replacedMaterials;
        private MaterialPropertyBlock _originalPanorama;

        internal Transform CameraPose => _cameraPose;
        internal Transform Panorama => _panorama;
        internal float MinimumViewHeight => _minimumViewHeight;
        internal float MinimumViewWidth => _minimumViewWidth;
        internal bool UseWoodenCards => _useWoodenCards;
        internal bool PreviewLampScoreEffect => _previewLampScoreEffect;

        internal CellBinding GetCell(int side, int lane, int row) =>
            (side == 0 ? _playerCells : _enemyCells)[lane * 2 + row];

        internal void Show(bool boss)
        {
            gameObject.SetActive(true);
            if (_snow)
            {
                _snow.Simulate(4f, false, true, true);
                _snow.Play();
            }

            if (!boss) return;
            _replacedMaterials = new Material[_bossSurfaces.Length];
            for (int i = 0; i < _bossSurfaces.Length; i++)
            {
                BossSurface surface = _bossSurfaces[i];
                _replacedMaterials[i] = surface.Renderer.sharedMaterial;
                surface.Renderer.sharedMaterial = surface.Material;
            }
        }

        internal void Hide()
        {
            if (_originalPanorama != null)
            {
                _panorama.GetComponent<Renderer>().SetPropertyBlock(_originalPanorama);
                _originalPanorama = null;
            }
            if (_replacedMaterials != null)
            {
                for (int i = 0; i < _bossSurfaces.Length; i++)
                    _bossSurfaces[i].Renderer.sharedMaterial = _replacedMaterials[i];
                _replacedMaterials = null;
            }
            if (_snow) _snow.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            gameObject.SetActive(false);
        }

        internal void UsePanorama(Texture texture)
        {
            if (!_panorama) return;
            var surface = _panorama.GetComponent<Renderer>();
            if (!surface) return;
            _originalPanorama = new MaterialPropertyBlock();
            surface.GetPropertyBlock(_originalPanorama);
            var overlay = new MaterialPropertyBlock();
            surface.GetPropertyBlock(overlay);
            overlay.SetTexture("_MainTex", texture);
            surface.SetPropertyBlock(overlay);
        }
    }
}
