using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static ProgressiveSample.WorkshopMenuWindow;

namespace ProgressiveSample
{
    public sealed class BackpackHud : MonoBehaviour
    {
        private readonly GameObject[] _cargoRows = new GameObject[ResourceCatalog.ResourceCount];
        private readonly TMP_Text[] _cargoAmounts = new TMP_Text[ResourceCatalog.ResourceCount];
        private CanvasGroup _visibility;
        private RectTransform _panel, _art, _fill, _contents;
        private TMP_Text _title, _count, _delta, _empty, _capacitySource;
        private Image _fillImage;
        private PlayerSuck _owner;
        private int _lastCount, _lastMax, _burstCount;
        private float _fillFrom, _fillTo, _fillShown, _fillStarted, _fillDuration;
        private float _feedbackUntil;
        private bool _initialized, _cargoDirty, _radarVisible;

        private void Awake()
        {
            _panel = (RectTransform)transform;
            _visibility = gameObject.AddComponent<CanvasGroup>();
            _visibility.alpha = 0f;
            _visibility.blocksRaycasts = false;
            _visibility.interactable = false;

            var left = new Vector2(0f, .5f);
            var well = CreateBox(transform, "IconWell", left, left, left, new Vector2(6f, 0f),
                new Vector2(76f, 76f), WorkshopUI.Ink);
            RoundPanel(well);
            var icon = new GameObject("Pack", typeof(RectTransform), typeof(RawImage));
            icon.transform.SetParent(well.transform, false);
            _art = (RectTransform)icon.transform;
            Stretch(_art, 0f, 0f, 0f, 0f);
            var artImage = icon.GetComponent<RawImage>();
            artImage.texture = Resources.Load<Texture2D>("ExpeditionBackpack");
            artImage.raycastTarget = false;

            _title = CreateText(transform, "Title", "Rucsac", 18f, TextAlignmentOptions.Left);
            _title.color = WorkshopUI.Muted;
            SetRect(_title.rectTransform, Vector2.up, Vector2.one, new Vector2(94f, -32f), new Vector2(-42f, -8f));
            var key = CreateBox(transform, "InventoryKey", Vector2.one, Vector2.one, Vector2.one,
                new Vector2(-12f, -9f), new Vector2(23f, 21f), WorkshopUI.Raised);
            RoundPanel(key);
            var keyLabel = CreateText(key.transform, "Key", "I", 14f, TextAlignmentOptions.Center);
            Stretch(keyLabel.rectTransform, 0f, 0f, 0f, 0f);

            _count = CreateText(transform, "Slots", "", 25f, TextAlignmentOptions.Left);
            _count.fontStyle = FontStyles.Bold;
            SetRect(_count.rectTransform, Vector2.up, Vector2.one, new Vector2(94f, -63f), new Vector2(-60f, -32f));
            _delta = CreateText(transform, "Transfer", "", 16f, TextAlignmentOptions.Right);
            SetRect(_delta.rectTransform, Vector2.one, Vector2.one, new Vector2(-68f, -63f), new Vector2(-15f, -33f));
            _delta.gameObject.SetActive(false);
            var rail = CreateBox(transform, "Capacity", Vector2.zero, Vector2.right, Vector2.zero,
                Vector2.zero, Vector2.zero, WorkshopUI.Raised);
            SetRect((RectTransform)rail.transform, Vector2.zero, Vector2.right, new Vector2(94f, 13f), new Vector2(-14f, 21f));
            RoundPanel(rail);
            var fill = CreateBox(rail.transform, "Fill", Vector2.zero, Vector2.up, Vector2.zero,
                Vector2.zero, Vector2.zero, WorkshopUI.Mint);
            _fill = (RectTransform)fill.transform;
            _fillImage = RoundPanel(fill);
            BuildContents();
        }

        private static Image RoundPanel(GameObject panel)
        {
            var image = panel.GetComponent<Image>();
            WorkshopUI.Round(image);
            image.raycastTarget = false;
            return image;
        }

        private void BuildContents()
        {
            var left = new Vector2(0f, .5f);
            var contents = CreateBox(transform, "Contents", Vector2.up, Vector2.up, Vector2.zero,
                new Vector2(0f, 8f), new Vector2(_panel.rect.width, 72f), WorkshopUI.Panel);
            _contents = (RectTransform)contents.transform;
            RoundPanel(contents);
            var label = CreateText(_contents, "Material", "Material", 17f, TextAlignmentOptions.Left);
            var units = CreateText(_contents, "Units", "Unități", 15f, TextAlignmentOptions.Right);
            units.color = WorkshopUI.Muted;
            SetRect(label.rectTransform, Vector2.up, Vector2.one, new Vector2(15f, -33f), new Vector2(-86f, -7f));
            SetRect(units.rectTransform, Vector2.one, Vector2.one, new Vector2(-84f, -33f), new Vector2(-15f, -7f));
            _empty = CreateText(_contents, "Empty", "Rucsacul e gol.", 17f, TextAlignmentOptions.Left);
            _empty.color = WorkshopUI.Muted;
            SetRect(_empty.rectTransform, Vector2.up, Vector2.one, new Vector2(15f, -62f), new Vector2(-14f, -35f));
            _capacitySource = CreateText(_contents, "Capacitate din siloz", "", 15f, TextAlignmentOptions.Left);
            _capacitySource.color = WorkshopUI.Mint;
            SetRect(_capacitySource.rectTransform, Vector2.zero, Vector2.right, new Vector2(15f, 4f), new Vector2(-14f, 28f));

            for (int i = 0; i < _cargoRows.Length; i++)
            {
                var res = ResourceCatalog.Get((ResourceType)i);
                var row = new GameObject(res.Type.ToString(), typeof(RectTransform));
                row.transform.SetParent(_contents, false);
                _cargoRows[i] = row;
                var specimen = WorkshopUI.ResourcePortrait(row.transform, res.Type);
                SetRect(specimen.rectTransform, left, left, new Vector2(13f, -13f), new Vector2(39f, 13f));
                var name = CreateText(row.transform, "Name", res.ShortNameRO, 17f, TextAlignmentOptions.Left);
                Stretch(name.rectTransform, 47f, 0f, -95f, 0f);
                var amount = CreateText(row.transform, "Amount", "", 17f, TextAlignmentOptions.Right);
                Stretch(amount.rectTransform, 100f, 0f, -15f, 0f);
                _cargoAmounts[i] = amount;
            }
            contents.SetActive(false);
        }

        private void OnDisable()
        {
            Unbind();
            if (_contents) _contents.gameObject.SetActive(false);
        }

        private void Unbind()
        {
            if (_owner) _owner.onCapturedItemsChanged -= OnCargoChanged;
            _owner = null;
            _initialized = false;
            if (_visibility) _visibility.alpha = 0f;
        }

        private void OnCargoChanged(int _) => _cargoDirty = true;

        private void LateUpdate()
        {
            var player = PlayerSuck.LocalInstance;
            if (!player)
            {
                if (_initialized)
                {
                    Unbind();
                    _contents.gameObject.SetActive(false);
                }
                return;
            }
            bool radar = TacticalRadarUI.Instance && TacticalRadarUI.Instance.IsRadarVisible;
            if (!_initialized || _radarVisible != radar)
            {
                _radarVisible = radar;
                _panel.anchoredPosition = new Vector2(radar ? 254f : 22f, 18f);
            }

            int count = player.currentCapacity;
            int max = player.maxCapacity;
            bool fresh = !_initialized || _owner != player;
            if (fresh)
            {
                Unbind();
                _owner = player;
                _owner.onCapturedItemsChanged += OnCargoChanged;
                _initialized = true;
                _cargoDirty = true;
                _visibility.alpha = 1f;
            }
            float now = Time.unscaledTime;
            bool reducedMotion = WorkshopUI.ReducedMotion;
            if (fresh || count != _lastCount || max != _lastMax)
            {
                _cargoDirty = true;
                UpdateSlots(count, max, now, fresh || max != _lastMax || reducedMotion);
                _lastCount = count;
                _lastMax = max;
            }
            if (_fillDuration > 0f || _feedbackUntil > 0f)
                Animate(now, reducedMotion);

            var kb = Keyboard.current;
            if (kb != null && !WorkshopUI.MenuOpen)
            {
                if (kb.iKey.wasPressedThisFrame)
                {
                    _contents.gameObject.SetActive(!_contents.gameObject.activeSelf);
                    _cargoDirty = true;
                }
                if (kb.escapeKey.wasPressedThisFrame) _contents.gameObject.SetActive(false);
            }
            if (_contents.gameObject.activeSelf && _cargoDirty) RefreshContents();
        }

        private void UpdateSlots(int count, int max, float now, bool snap)
        {
            bool full = count >= max;
            _title.text = full ? "Rucsac plin" : "Rucsac";
            _title.color = full ? WorkshopUI.Honey : WorkshopUI.Muted;
            _count.text = $"{count} <size=72%><color=#CAD1C1>/ {max}</color></size>";
            _fillImage.color = full ? WorkshopUI.Honey : WorkshopUI.Mint;
            _fillFrom = _fillShown;
            _fillTo = Mathf.Clamp01((float)count / max);
            if (snap)
            {
                SetFill(_fillTo);
                EndFeedback();
                return;
            }

            int change = count - _lastCount;
            bool sameBurst = now < _feedbackUntil && (change > 0) == (_burstCount > 0);
            _burstCount = sameBurst ? _burstCount + change : change;
            _feedbackUntil = now + .62f;
            _fillStarted = now;
            _fillDuration = change > 0 ? .18f : .24f;
            _delta.text = change > 0 ? $"+{_burstCount}" : $"−{-(long)_burstCount}";
            _delta.color = change > 0 ? WorkshopUI.Mint : WorkshopUI.Honey;
            _delta.gameObject.SetActive(true);
        }

        private void Animate(float now, bool reducedMotion)
        {
            if (reducedMotion)
            {
                SetFill(_fillTo);
                EndFeedback();
                return;
            }
            if (_fillDuration > 0f)
            {
                float t = Mathf.Clamp01((now - _fillStarted) / _fillDuration);
                float ease = 1f - (1f - t) * (1f - t) * (1f - t);
                SetFill(Mathf.Lerp(_fillFrom, _fillTo, ease));
                float pulse = Mathf.Sin(t * Mathf.PI) * (_burstCount > 0 ? .055f : -.055f);
                _art.localScale = new Vector3(1f + pulse, 1f - pulse, 1f);
                if (t >= 1f) _fillDuration = 0f;
            }
            float left = _feedbackUntil - now;
            if (left <= 0f) EndFeedback();
            else _delta.alpha = Mathf.Clamp01(left / .14f);
        }

        private void SetFill(float value)
        {
            _fillShown = value;
            _fill.anchorMax = new Vector2(value, 1f);
        }

        private void EndFeedback()
        {
            _fillDuration = 0f;
            _feedbackUntil = 0f;
            _art.localScale = Vector3.one;
            _delta.gameObject.SetActive(false);
        }

        private void RefreshContents()
        {
            _cargoDirty = false;
            int visible = 0;
            for (int i = 0; i < _cargoRows.Length; i++)
            {
                double units = _owner.GetCarriedUnits((ResourceType)i);
                var row = _cargoRows[i];
                row.SetActive(units > 0);
                if (units <= 0) continue;
                float top = -34f - 26f * visible++;
                SetRect((RectTransform)row.transform, Vector2.up, Vector2.one, new Vector2(0f, top - 26f), new Vector2(0f, top));
                _cargoAmounts[i].text = new BigDouble(units).Format();
            }
            _empty.gameObject.SetActive(visible == 0);
            int linked = PlayerUpgrades.SiloBagSlots;
            _capacitySource.text = linked > 0
                ? $"{_owner.maxCapacity - linked} din rucsac · {linked} de la siloz"
                : "Silozul adaugă 1 loc la 16 unități noi.";
            _contents.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 70f + Mathf.Max(1, visible) * 26f);
        }
    }
}
