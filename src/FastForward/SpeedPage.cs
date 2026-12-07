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

        private static string[] ModTabs()
        {
            return new string[] { T("Speed"), T("Options") };
        }

        private void ModPage(int tab)
        {
            if (tab == 1) OptionsTab(); else SpeedTab();
        }

        private void SpeedTab()
        {
            bool ingame = InGame(), paused = ingame && CurrentScale() < 0.001f;
            int active = EffectiveTarget();

            string big, sub;
            Color color;
            GetStatus(out big, out color, out sub);
            Ui.BeginCard();
            Rect top = Ui.Line(54);
            Ui.Text(top, ingame || _targetSpeed > 0 ? big : "1x", 44, color, TextAnchor.MiddleLeft, true);
            if (ingame)
                Ui.Text(top, GetInt(_fHour).ToString("00") + ":" + GetInt(_fMinutes).ToString("00"), 28, Ui.Chalk, TextAnchor.MiddleRight, false);
            Rect low = Ui.Line(22);
            Ui.Text(new Rect(low.x, low.y, low.width * 0.55f, low.height), sub, 14, Ui.Dust, TextAnchor.MiddleLeft, false);
            Ui.Text(new Rect(low.x + low.width * 0.55f, low.y, low.width * 0.45f, low.height),
                (ingame ? T("Day {0}", GetInt(_fDay)) + "  ·  " : "") + Mathf.RoundToInt(_fpsSmoothed) + " FPS", 14,
                _fpsSmoothed < 25f ? Ui.Warn : Ui.Dust, TextAnchor.MiddleRight, false);
            Ui.EndCard();

            Ui.BeginCard();
            string[] names = new string[_speeds.Length], keys = new string[_speeds.Length];
            int selected = -1, shown = active > 0 ? active : Mathf.Clamp(_lastNonZeroScale, 1, _maxSpeed);
            for (int i = 0; i < _speeds.Length; i++)
            {
                names[i] = _speeds[i] + "x";
                keys[i] = (i + 1).ToString();
                if ((active > 0 || ingame) && shown == _speeds[i]) selected = i;
            }
            int pick = Ui.Segment(Ui.Line(52), names, keys, selected);
            if (pick >= 0) SetSpeed(_speeds[pick]);
            Ui.Space(10);
            int slid = Mathf.RoundToInt(Ui.Slider(shown, 1, _maxSpeed));
            if (slid != shown) SetSpeed(slid);
            Ui.Space(10);
            Rect[] b = Ui.Row(40, 1.6f, 1.6f, 0.6f, 0.6f);
            if (Ui.Button(b[0], paused ? Ic.Play : Ic.Pause, paused ? T("Resume") : T("Pause"), paused, GameReady())) TogglePause();
            if (Ui.Button(b[1], T("Normal"), false, active != 0)) ResetToNormal();
            if (Ui.Button(b[2], Ic.Minus, null, false, true)) StepSpeed(-1);
            if (Ui.Button(b[3], Ic.Plus, null, false, true)) StepSpeed(+1);
            Ui.EndCard();

            Ui.Note((_modifier != "none" ? _modifierEntry.Value + " + " : "")
                + T("1–9 speed, 0 normal, +/– finer, {0} pauses.", _pauseKey), Ui.Dust);
        }

        private void OptionsTab()
        {
            Ui.BeginList();
            bool block = Ui.Toggle(_blockGameSpeed, T("Only the mod sets the speed"), T("The game's speed keys are off"));
            if (block != _blockGameSpeed) { _blockGameSpeed = block; SavePrefs(); }
            SaveToggle(_smartAiEntry, _cat, T("Use spare frame time"), T("More AI work only while the frame rate holds"));
            if (_smartAiEntry.Value) Ui.KeyValue(T("Extra AI work right now"), BoostStatus(), Ui.Chalk);
            Ui.EndList();

            Ui.Section(T("Experimental"));
            Ui.BeginList();
            SaveToggle(_lightAiEntry, _lightAiEntry.Category, T("Lighter AI at high speed"), T("More FPS at 100x (experimental)"));
            Ui.EndList();
            if (_lightAiEntry.Value)
                Ui.Note(T("Experimental and not fully tested: above 6x the mod does less AI work per frame. Students may arrive late or learn less. Turn it off if you notice problems."), Ui.Warn);
        }
    }
}
