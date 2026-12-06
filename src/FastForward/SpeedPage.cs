
using UnityEngine;

namespace AcademiaMods
{
    public partial class AcademiaMod
    {
        private static Color SpeedColor(int s)
        {
            if (s <= 1) return Ui.Chalk;
            if (s <= 3) return Ui.Good;
            if (s <= 10) return new Color(1f, 0.85f, 0.35f);
            if (s <= 25) return new Color(1f, 0.65f, 0.3f);
            return new Color(1f, 0.47f, 0.42f);
        }

        private string ModBadge()
        {
            if (!InGame()) return null;
            float cur = CurrentScale();
            return cur < 0.001f ? "II" : Mathf.RoundToInt(cur) + "x";
        }

        private void GetStatus(out string big, out Color color, out string sub)
        {
            if (!InGame())
            {
                big = _targetSpeed > 0 ? _targetSpeed + "x" : "–";
                color = Ui.Dust;
                sub = T("No save loaded");
                return;
            }
            float cur = CurrentScale();
            if (cur < 0.001f)
            {
                big = T("Pause");
                color = new Color(0.65f, 0.8f, 1f);
                sub = Locked() ? T("Stopped by the game") : T("Paused");
                return;
            }
            int s = Mathf.RoundToInt(cur);
            big = s + "x";
            color = SpeedColor(s);
            if (Locked()) sub = T("Locked by the game");
            else if (_targetSpeed > 0) sub = T("Holding this speed");
            else sub = T("Normal speed");
        }

        private void ModPage()
        {
            bool ingame = InGame();
            int active = EffectiveTarget();

            string big, sub;
            Color color;
            GetStatus(out big, out color, out sub);
            Ui.BeginCard();
            Rect top = Ui.Line(42);
            Ui.Icon(new Rect(top.x, top.y + Ui.S(8), Ui.S(26), Ui.S(26)), Ic.Speed, color);
            top.x += Ui.S(36);
            top.width -= Ui.S(36);
            Ui.Text(top, big, 32, color, TextAnchor.MiddleLeft, true);
            if (ingame)
                Ui.Text(top, GetInt(_fHour).ToString("00") + ":" + GetInt(_fMinutes).ToString("00"), 24, Ui.Chalk, TextAnchor.MiddleRight, false);
            Rect low = Ui.Line(20);
            low.x += Ui.S(36);
            low.width -= Ui.S(36);
            Ui.Text(low, sub, 12, Ui.Dust, TextAnchor.MiddleLeft, false);
            Ui.Text(low, (ingame ? T("Day {0}", GetInt(_fDay)) + "  ·  " : "") + Mathf.RoundToInt(_fpsSmoothed) + " FPS", 12,
                _fpsSmoothed < 25f ? Ui.Warn : Ui.Dust, TextAnchor.MiddleRight, false);
            Ui.EndCard();

            Ui.Section(Ic.Speed, T("Speed"));
            Ui.BeginCard();
            for (int row = 0; row * 3 < _speeds.Length; row++)
            {
                if (row > 0) Ui.Space(6);
                Rect[] c = Ui.Row(34, 1, 1, 1);
                for (int col = 0; col < 3 && row * 3 + col < _speeds.Length; col++)
                {
                    int i = row * 3 + col, s = _speeds[i];
                    if (Ui.Button(c[col], s + "x", active == s)) SetSpeed(s);

                    Ui.Text(new Rect(c[col].x + Ui.S(7), c[col].y + Ui.S(3), Ui.S(12), Ui.S(12)), (i + 1).ToString(), 9,
                        active == s ? Color.white : Ui.Dust, TextAnchor.UpperLeft, false);
                }
            }
            Ui.Space(6);
            bool paused = ingame && CurrentScale() < 0.001f;
            Rect[] b = Ui.Row(32, 1.5f, 0.7f, 1.4f, 0.7f);
            if (Ui.Button(b[0], paused ? T("Resume") : T("Pause"), paused, GameReady())) TogglePause();
            if (Ui.Button(b[1], "–", false)) StepSpeed(-1);
            if (Ui.Button(b[2], T("Normal"), active == 0)) ResetToNormal();
            if (Ui.Button(b[3], "+", false)) StepSpeed(+1);
            Ui.Space(6);
            int shown = active > 0 ? active : Mathf.Clamp(_lastNonZeroScale, 1, _maxSpeed);
            int slid = Mathf.RoundToInt(Ui.Slider(shown, 1, _maxSpeed));
            if (slid != shown) SetSpeed(slid);
            Ui.EndCard();

            Ui.Section(Ic.Lock, T("Options"));
            Ui.BeginCard();
            bool block = Ui.Toggle(_blockGameSpeed, T("Only the mod sets the speed"),
                T("The game's speed keys are off"), Ic.Lock, Ui.Dust);
            if (block != _blockGameSpeed) { _blockGameSpeed = block; SavePrefs(); }
            Ui.EndCard();

            Ui.Section(Ic.Warn, T("Experimental"));
            Ui.BeginCard();
            bool light = Ui.Toggle(_lightAiEntry.Value, T("Lighter AI at high speed"), T("More FPS at 100x (experimental)"), Ic.Warn, Ui.Bad);
            if (light != _lightAiEntry.Value) { _lightAiEntry.Value = light; _lightAiEntry.Category.SaveToFile(false); }
            Ui.Note(T("Experimental and not fully tested: above 6x the mod does less AI work per frame. Students may arrive late or learn less. Turn it off if you notice problems."), Ui.Bad);
            Ui.EndCard();

            Ui.Note((_modifier != "none" ? _modifierEntry.Value + " + " : "")
                + T("1–9 speed, 0 normal, +/– finer, {0} pauses.", _pauseKey), Ui.Dust);
        }
    }
}
