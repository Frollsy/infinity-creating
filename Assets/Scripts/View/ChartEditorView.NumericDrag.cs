using System;
using UnityEngine;

namespace InfinityCreating.View
{
    public sealed partial class ChartEditorView
    {
        int dragField = -1;
        string dragOriginal;
        bool dragWasPending;
        float dragOrigin;
        double dragInitial;
        GimmickDocument.Clip dragRange;

        void NumericLabel(string caption,int index,float x,float y,float w)
        {
            var rect = ui.At(x,y,w,28);
            var e = Event.current;
            bool numeric = index == 0 || index == 1 || index == 3 || index == 4 || index == 6;
            bool hover = numeric && GUI.enabled && rect.Contains(e.mousePosition);
            bool active = dragField == index;
            Label(caption,x,y,w,28,14,hover || active ? ModernUi.Cyan : ModernUi.TextDim);
            if (hover || active) ui.PanelRect(ui.At(x,y+25,w-6,1),ModernUi.Cyan);
            if (!hover || dragField >= 0 || e.type != EventType.MouseDown || e.button != 0) return;
            string raw = values[index];
            dragRange = null;
            if (index == 0 && picked.Count == 1)
            {
                if (!VsmTimeline.TryBeatRange(raw,out dragInitial,out double end,out _,out _)) return;
                dragRange = new GimmickDocument.Clip { Beat=dragInitial, End=end, Fields=(string[])values.Clone() };
            }
            else if (!ChartDocument.TryNumber(raw,out dragInitial))
            {
                if (picked.Count == 1 || raw.Trim().Length != 0)
                {
                    Report("请先填入数字，再拖动标签。");
                    return;
                }
                dragInitial = 0;
            }
            dragField = index;
            dragOriginal = raw;
            dragWasPending = pendingFields;
            dragOrigin = e.mousePosition.x;
            GUI.FocusControl(null);
            GUIUtility.hotControl = numericControl;
            e.Use();
        }

        int numericControl;
        void HandleNumericDrag()
        {
            numericControl = GUIUtility.GetControlID(FocusType.Passive);
            if (dragField < 0) return;
            var e = Event.current;
            bool cancel = e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape;
            if (e.type == EventType.MouseDrag)
            {
                double pixels = (e.mousePosition.x-dragOrigin)/ui.Scale;
                if (Math.Abs(pixels) < 2) values[dragField] = dragOriginal;
                else
                {
                    double step = dragField == 6 ? .12 : dragField <= 1 ? .025 : .1;
                    double v = dragInitial + pixels * step * (e.shift ? .1 : 1);
                    v = Math.Round(v,dragField == 6 || e.control ? 0 : 5);
                    if (dragField == 1) v = Math.Max(0,v);
                    if (dragField == 6) v = Math.Clamp(v,-1,int.MaxValue);
                    values[dragField] = dragRange != null ? dragRange.At(v)[0] : ChartDocument.Number(v);
                }
                pendingFields = dragWasPending || values[dragField] != dragOriginal;
                refreshLive = true;
                e.Use();
            }
            if (cancel || e.rawType == EventType.MouseUp)
            {
                int field = dragField;
                dragField = -1;
                GUIUtility.hotControl = 0;
                if (cancel)
                {
                    values[field] = dragOriginal;
                    pendingFields = dragWasPending;
                    refreshLive = true;
                }
                else if (values[field] != dragOriginal && !dragWasPending) CommitInspector();
                e.Use();
            }
            else if (e.type == EventType.KeyDown) e.Use();
        }
    }
}
