using UnityEngine;
using UnityEngine.UI;

namespace CardGame.UI
{
    public class Tinter : MonoBehaviour
    {
        private Graphic[] _graphics;
        private Color[] _base;
        private bool _cached;

        private void Cache()
        {
            _graphics = GetComponentsInChildren<Graphic>(true);
            _base = new Color[_graphics.Length];
            for (int i = 0; i < _graphics.Length; i++) _base[i] = _graphics[i].color;
            _cached = true;
        }

        public void SetGray(bool gray)
        {
            if (!_cached) Cache();
            for (int i = 0; i < _graphics.Length; i++)
            {
                if (_graphics[i] == null) continue;
                Color b = _base[i];
                _graphics[i].color = gray
                    ? new Color(b.r * 0.42f, b.g * 0.42f, b.b * 0.42f, b.a)
                    : b;
            }
        }
    }

}
