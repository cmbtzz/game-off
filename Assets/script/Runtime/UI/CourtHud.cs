using UnityEngine;

internal sealed class CourtHud
{
    private readonly Camera view;
    private readonly CameraRig rig;
    private readonly PlayerMotor motor;
    private readonly RoomFlow room;
    private readonly SlidingRegister register;
    private GUIStyle titleStyle;
    private GUIStyle labelStyle;

    public CourtHud(Camera view, CameraRig rig, PlayerMotor motor, RoomFlow room, SlidingRegister register)
    {
        this.view = view;
        this.rig = rig;
        this.motor = motor;
        this.room = room;
        this.register = register;
    }

    public void Draw(string chapterTitle, string routeHint, bool mouseCaptured, float seamTolerance)
    {
        Color ink = new Color(0.10f, 0.10f, 0.10f);
        titleStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 17, fontStyle = FontStyle.Bold, normal = { textColor = ink } };
        labelStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 15, wordWrap = true, normal = { textColor = ink } };

        bool marked = motor.SelectEdge(motor.Foot.x, out InkEdge edge, out InkEdge arrival);
        bool ready = marked && ProjectionGeometry.TryGetEntry(view, seamTolerance, motor.Foot.x, edge, arrival, out _);
        string mode = rig.BetweenViews ? "SHIFTING" : view.orthographic ? "ORTHO" : "PERSPECTIVE";
        string objective;
        if (room.Complete)
            objective = room.LastChapter ? "Survey complete. Enter to replay the courts." : "Court complete. Enter to continue.";
        else if (rig.BetweenViews) objective = rig.TargetOrtho ? "Flattening the court..." : "Restoring perspective...";
        else if (room.Seal && !room.Seal.Collected && room.Seal.Underfoot(motor.CurrentPlatform, motor.Foot))
            objective = room.Seal.BlindEmboss ? "Blind impression underfoot. Flatten the page to reveal it." : "Seal underfoot. Restore perspective to take its impression.";
        else if (room.Seal && !room.Seal.Collected && room.StandingOnGoal(motor.CurrentPlatform, motor.Foot))
            objective = string.IsNullOrEmpty(routeHint) ? "The return ring needs a seal. Follow the floor arrows to the diamond." : routeHint;
        else if (register && marked && (edge.slide || arrival.slide) && !rig.InOrtho)
            objective = edge.AtStop && arrival.AtStop ? "At this seam's stop. Shift now to hold the landing." : "Wait for this edge's stop, then Shift to hold the landing.";
        else if (register && marked && (!edge.AtStop || !arrival.AtStop))
            objective = "Held outside the brackets. Return to perspective to release the landing.";
        else if (room.StandingOnGoal(motor.CurrentPlatform, motor.Foot)) objective = "Press Shift to restore perspective and finish.";
        else if (motor.CurrentPlatform == room.GoalPlatform && (!room.Seal || room.Seal.Collected)) objective = "Walk onto the target ring.";
        else if (!string.IsNullOrEmpty(routeHint) && (!marked || !rig.InOrtho)) objective = routeHint;
        else if (room.Seal && !marked) objective = "Plain strokes are arrivals. Leave from an arrow.";
        else if (room.Seal && !rig.InOrtho) objective = "Stand on an arrow and flatten the court to follow it.";
        else if (!marked) objective = motor.CurrentPlatform != motor.SpawnPlatform ? "Follow the gallery to the ink line beneath the twin arch." : "Find an inked edge. Look to your right.";
        else if (!view.orthographic) objective = "Reach the ring. Press Shift to flatten the court.";
        else if (!ready) objective = "Seam closed. Hold F or turn to line up the ink.";
        else if (string.IsNullOrEmpty(routeHint) && !room.Seal && !edge.north && arrival.platform == motor.SpawnPlatform && motor.PairCount > 1)
            objective = "This arch returns to the start. Find the twin arch on your right.";
        else objective = edge.north ? "Seam open. Cross the ink line (W)." : "Seam open. Back across the ink line (S).";
        if (room.Seal && !room.Complete)
            objective = (room.Seal.Collected ? "SEAL TAKEN / " : room.Seal.BlindEmboss ? "BLIND SEAL / " : "SEAL MISSING / ") + objective;

        const int padding = 16;
        float width = Mathf.Min(525f, Screen.width - padding * 2f);
        if (width <= 0f)
            return;

        float textWidth = Mathf.Max(1f, width - 24f);
        string controls = !mouseCaptured ? "Click to resume   ·   Q Quit"
            : room.Complete ? "Enter Continue   ·   R Restart court   ·   Esc Release mouse"
            : "WASD Move   ·   Mouse Look   ·   Shift View   ·   F Align   ·   R Reset   ·   Esc Mouse";
        float hintHeight = labelStyle.CalcHeight(new GUIContent(objective), textWidth);
        float keysHeight = labelStyle.CalcHeight(new GUIContent(controls), textWidth);
        Color previousColor = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, 0.94f);
        GUI.DrawTexture(new Rect(padding, padding, width, 37f + hintHeight), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(padding, Screen.height - padding - keysHeight - 8f, width, keysHeight + 8f), Texture2D.whiteTexture);
        GUI.color = ink;
        GUI.DrawTexture(new Rect(padding, padding, 3f, 37f + hintHeight), Texture2D.whiteTexture);
        GUI.color = previousColor;
        GUI.Label(new Rect(28f, 21f, textWidth, 23f), $"{chapterTitle}  /  {motor.CurrentPlatform.name}  /  {mode}", titleStyle);
        GUI.Label(new Rect(28f, 44f, textWidth, hintHeight), objective, labelStyle);
        GUI.Label(new Rect(28f, Screen.height - padding - keysHeight - 4f, textWidth, keysHeight), controls, labelStyle);

        if (!mouseCaptured)
        {
            GUI.Label(new Rect(padding, 55f + hintHeight, width, 30f), "Click the view to capture the mouse.", labelStyle);
            return;
        }

        if (!rig.InPerspective)
            return;

        float x = Screen.width * 0.5f;
        float y = Screen.height * 0.5f;
        GUI.color = ink;
        GUI.DrawTexture(new Rect(x - 4f, y, 9f, 1f), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(x, y - 4f, 1f, 9f), Texture2D.whiteTexture);
        GUI.color = previousColor;
    }
}
