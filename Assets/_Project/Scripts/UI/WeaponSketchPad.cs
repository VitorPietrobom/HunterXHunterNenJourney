using System.Collections.Generic;
using UnityEngine;

namespace HunterAwakening
{
    /// <summary>
    /// "Draw its weapon" on the Hatsu page: draw the blade with the mouse above a real hilt, pick the handle, and the
    /// drawing is written into the script's weapon (its outline). Mirrored, you draw one edge and the other side
    /// follows; otherwise you go round the whole shape. Details such as teeth or eyes are left to the code (or to
    /// your own AI, which can work from a description or a photo of a drawing). A drawing on paper can be traced from
    /// a photo too (WeaponPhoto).
    /// </summary>
    public class WeaponSketchPad
    {
        // The canvas, in metres: along = out from the guard (up the screen), across + = the cutting edge (right).
        const float AlongMin = -0.15f, AlongMax = 1.35f, AcrossHalf = 0.4f;

        public bool Open { get; private set; }

        string source;
        List<WeaponSketch.Span> weapons = new List<WeaponSketch.Span>();
        int index;
        string handle = "sword";
        bool mirrored = true;
        bool drawing;
        readonly List<Vector2> stroke = new List<Vector2>();
        List<Vector2> outline;
        string status;
        System.Action<string, string> done;

        // Tracing a photo of a drawing on paper.
        bool photoMode;
        WeaponPhoto.Photo photo;
        Texture2D photoTex;
        Vector2? guardPx, tipPx;
        List<Vector2> edgePx, traced;
        float length = 0.85f;
        string pathField = "", photoStatus;
        List<string> recent;

        /// <summary>Opens the pad on the script's weapons; done gets the new script and a line to show (or nulls if cancelled).</summary>
        public void Begin(string script, System.Action<string, string> onDone)
        {
            source = script;
            weapons = WeaponSketch.FindWeapons(script);
            done = onDone;
            Open = weapons.Count > 0;
            Select(0);
        }

        void Select(int i)
        {
            if (weapons.Count == 0) return;
            index = (i % weapons.Count + weapons.Count) % weapons.Count;
            handle = WeaponSketch.ReadHandle(source, weapons[index]);
            if (System.Array.IndexOf(WeaponSketch.Handles, handle) < 0) handle = "sword";
            outline = WeaponSketch.ReadOutline(source, weapons[index]);
            stroke.Clear();
            drawing = false;
            ClosePhoto();
            status = outline != null ? "This is its blade now. Draw over it to change it." : "Draw its blade above the hilt.";
        }

        public void Draw(Rect area)
        {
            HudGui.Fill(area, new Color(0.04f, 0.05f, 0.07f, 0.97f));
            float h = area.height - 70f;
            float w = h * (2f * AcrossHalf) / (AlongMax - AlongMin);
            var canvas = new Rect(area.x + 24f, area.y + 46f, w, h);
            if (photoMode)
            {
                GUI.Label(new Rect(area.x + 24f, area.y + 12f, area.width - 48f, 24f), "TRACE A DRAWING ON PAPER", HudGui.Header);
                float pw = (area.width - 48f) * 0.6f;
                var picture = new Rect(area.x + 24f, area.y + 46f, pw, h);
                DrawPhoto(picture);
                DrawPhotoControls(new Rect(picture.xMax + 28f, area.y + 46f, area.xMax - picture.xMax - 52f, h));
                return;
            }
            GUI.Label(new Rect(area.x + 24f, area.y + 12f, area.width - 48f, 24f), "DRAW ITS WEAPON", HudGui.Header);

            HandleMouse(canvas);
            DrawCanvas(canvas);
            DrawControls(new Rect(canvas.xMax + 28f, area.y + 46f, area.xMax - canvas.xMax - 52f, h));
        }

        // ------------------------------------------------------------------ the canvas

        Vector2 ToScreen(Rect c, Vector2 m) => new Vector2(
            c.x + (m.y + AcrossHalf) / (2f * AcrossHalf) * c.width,
            c.yMax - (m.x - AlongMin) / (AlongMax - AlongMin) * c.height);

        Vector2 ToMetres(Rect c, Vector2 s) => new Vector2(
            Mathf.Clamp(AlongMin + (c.yMax - s.y) / c.height * (AlongMax - AlongMin), 0f, AlongMax),
            Mathf.Clamp((s.x - c.x) / c.width * 2f * AcrossHalf - AcrossHalf, -AcrossHalf, AcrossHalf));

        void HandleMouse(Rect c)
        {
            var e = Event.current;
            if (e.type == EventType.MouseDown && e.button == 0 && c.Contains(e.mousePosition))
            {
                drawing = true;
                stroke.Clear();
                stroke.Add(ToMetres(c, e.mousePosition));
                e.Use();
            }
            else if (e.type == EventType.MouseDrag && drawing)
            {
                var m = ToMetres(c, e.mousePosition);
                if ((m - stroke[stroke.Count - 1]).sqrMagnitude > 0.004f * 0.004f) stroke.Add(m);
                e.Use();
            }
            else if (e.rawType == EventType.MouseUp && drawing)
            {
                drawing = false;
                var shape = WeaponSketch.ToOutline(stroke, mirrored, out string problem);
                if (shape != null)
                {
                    outline = shape;
                    status = $"<color=#9fd49f>Got it</color> — {outline.Count} points. Draw again to change it, or use it.";
                }
                else status = $"<color=#ff8a80>{problem}</color>";
                stroke.Clear();
                e.Use();
            }
        }

        void DrawCanvas(Rect c)
        {
            HudGui.Fill(c, new Color(0.09f, 0.1f, 0.13f));
            // A 10 cm grid, the centre line and the guard.
            for (float a = 0f; a <= AlongMax + 0.001f; a += 0.1f)
            {
                var y = ToScreen(c, new Vector2(a, 0f)).y;
                HudGui.Fill(new Rect(c.x, y, c.width, 1f), new Color(1f, 1f, 1f, a < 0.001f ? 0.35f : 0.06f));
            }
            for (float x = -AcrossHalf + 0.1f; x < AcrossHalf - 0.001f; x += 0.1f)
            {
                var sx = ToScreen(c, new Vector2(0f, x)).x;
                HudGui.Fill(new Rect(sx, c.y, 1f, c.height), new Color(1f, 1f, 1f, Mathf.Abs(x) < 0.001f ? 0.14f : 0.06f));
            }
            GUI.Label(new Rect(c.x + 4f, c.y + 2f, c.width, 18f), "<size=11><color=#b9b3a6>tip ↑   ·   edge →   ·   grid 10 cm</color></size>", HudGui.Small);

            // The hilt it sits on.
            var hiltColor = new Color(0.35f, 0.3f, 0.26f);
            var guardColor = new Color(0.55f, 0.5f, 0.42f);
            float grip = handle == "spear" || handle == "staff" || handle == "axe" || handle == "hammer" ? 0.025f : 0.032f;
            var gripTop = ToScreen(c, new Vector2(0f, -grip));
            var gripBottom = ToScreen(c, new Vector2(AlongMin, grip));
            HudGui.Fill(Rect.MinMaxRect(gripTop.x, gripTop.y, gripBottom.x, gripBottom.y), hiltColor);
            float guard = handle switch
            {
                "sword" => 0.11f, "greatsword" => 0.16f, "rapier" => 0.08f, "dagger" => 0.06f, "katana" => 0.045f, _ => 0f,
            };
            if (guard > 0f)
            {
                var g0 = ToScreen(c, new Vector2(0f, -guard));
                var g1 = ToScreen(c, new Vector2(-0.025f, guard));
                HudGui.Fill(Rect.MinMaxRect(g0.x, g0.y, g1.x, g1.y), guardColor);
            }

            // The blade: filled, then outlined.
            var shape = drawing ? LiveShape() : outline;
            if (shape != null && shape.Count >= 3 && !drawing) FillPolygon(c, shape, new Color(0.55f, 0.8f, 1f, 0.55f));
            if (shape != null && shape.Count >= 2) Polyline(c, shape, !drawing, new Color(0.75f, 0.92f, 1f), 2f);
        }

        /// <summary>The stroke so far, mirrored if the pad mirrors.</summary>
        List<Vector2> LiveShape()
        {
            if (!mirrored) return new List<Vector2>(stroke);
            var shape = new List<Vector2>();
            foreach (var p in stroke) shape.Add(new Vector2(p.x, Mathf.Abs(p.y)));
            for (int i = stroke.Count - 1; i >= 0; i--) shape.Add(new Vector2(stroke[i].x, -Mathf.Abs(stroke[i].y)));
            return shape;
        }

        /// <summary>Fills a polygon a couple of pixels at a time (even-odd rows).</summary>
        void FillPolygon(Rect c, List<Vector2> shape, Color color)
        {
            var pts = new List<Vector2>(shape.Count);
            foreach (var p in shape) pts.Add(ToScreen(c, p));
            float top = float.MaxValue, bottom = float.MinValue;
            foreach (var p in pts) { top = Mathf.Min(top, p.y); bottom = Mathf.Max(bottom, p.y); }
            var xs = new List<float>();
            for (float y = top + 1f; y < bottom; y += 2f)
            {
                xs.Clear();
                for (int i = 0; i < pts.Count; i++)
                {
                    var a = pts[i];
                    var b = pts[(i + 1) % pts.Count];
                    if ((a.y <= y) == (b.y <= y)) continue;
                    xs.Add(a.x + (y - a.y) / (b.y - a.y) * (b.x - a.x));
                }
                xs.Sort();
                for (int i = 0; i + 1 < xs.Count; i += 2) HudGui.Fill(new Rect(xs[i], y - 1f, xs[i + 1] - xs[i], 2f), color);
            }
        }

        void Polyline(Rect c, List<Vector2> shape, bool closed, Color color, float width)
        {
            int n = closed ? shape.Count : shape.Count - 1;
            for (int i = 0; i < n; i++) Line(ToScreen(c, shape[i]), ToScreen(c, shape[(i + 1) % shape.Count]), color, width);
        }

        static void Line(Vector2 a, Vector2 b, Color color, float width)
        {
            var d = b - a;
            float len = d.magnitude;
            if (len < 0.5f) return;
            var matrix = GUI.matrix;
            var old = GUI.color;
            GUI.color = color;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, a);
            GUI.DrawTexture(new Rect(a.x, a.y - width / 2f, len, width), Texture2D.whiteTexture);
            GUI.matrix = matrix;
            GUI.color = old;
        }

        // ------------------------------------------------------------------ the controls

        void DrawControls(Rect r)
        {
            GUILayout.BeginArea(r);
            if (weapons.Count > 1)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label($"Weapon {index + 1} of {weapons.Count} in the script", HudGui.Label);
                if (GUILayout.Button("Next", HudGui.Fit("Next", 70))) Select(index + 1);
                GUILayout.EndHorizontal();
            }
            GUILayout.Label("HOW TO DRAW", HudGui.Section);
            GUILayout.Label(mirrored
                ? "Hold the left button and draw <b>one edge</b> of the blade, from the guard out to the tip: the other side is mirrored for you."
                : "Hold the left button and draw <b>round the whole blade</b> once — the edge is on the right, the back on the left. Let go to close it.",
                HudGui.Wrap);
            GUILayout.BeginHorizontal();
            if (GUILayout.Toggle(mirrored, " Symmetric (draw one edge)", GUI.skin.button, GUILayout.Height(26)) != mirrored) mirrored = true;
            if (GUILayout.Toggle(!mirrored, " Any shape (draw round it)", GUI.skin.button, GUILayout.Height(26)) == mirrored) mirrored = false;
            GUILayout.EndHorizontal();

            GUILayout.Space(8);
            GUILayout.Label("HELD BY", HudGui.Section);
            for (int row = 0; row < WeaponSketch.Handles.Length; row += 3)
            {
                GUILayout.BeginHorizontal();
                for (int i = row; i < Mathf.Min(row + 3, WeaponSketch.Handles.Length); i++)
                {
                    string kind = WeaponSketch.Handles[i];
                    if (GUILayout.Toggle(handle == kind, kind, GUI.skin.button, GUILayout.Height(26)) && handle != kind) handle = kind;
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.Label("<size=12><color=#b9b3a6>The handle decides the grip: a katana or greatsword is two-handed, a spear holds the blade at the end of its shaft.</color></size>", HudGui.Wrap);

            GUILayout.Space(8);
            if (!string.IsNullOrEmpty(status)) GUILayout.Label(status, HudGui.Wrap);
            GUILayout.FlexibleSpace();
            GUILayout.Label("<size=12><color=#b9b3a6>Drew it on paper? Photograph it and trace the photo:</color></size>", HudGui.Wrap);
            if (GUILayout.Button("Trace a photo of my drawing", GUILayout.Height(28))) OpenPhoto();
            GUILayout.Space(4);
            GUILayout.Label("<size=12><color=#b9b3a6>Teeth, fins, eyes, gems and a round guard are <b>parts</b> in the code (OWN DESIGN in the API) — " +
                            "or describe it, or send a photo of a drawing, to your own AI:</color></size>", HudGui.Wrap);
            if (GUILayout.Button("Copy a prompt to design it with my AI", GUILayout.Height(28)))
            {
                GUIUtility.systemCopyBuffer = HatsuLibrary.WeaponPrompt(source);
                status = "Prompt copied — paste it into your AI with your description or drawing, then paste its script back on the Hatsu page.";
            }
            GUILayout.Space(6);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Cancel", HudGui.Fit("Cancel", 110), GUILayout.Height(32)))
            {
                ClosePhoto();
                Open = false;
                done?.Invoke(null, null);
            }
            if (GUILayout.Button("Clear", HudGui.Fit("Clear", 90), GUILayout.Height(32)))
            {
                outline = null;
                status = "Draw its blade above the hilt.";
            }
            GUI.enabled = outline != null;
            if (GUILayout.Button("Use this weapon", HudGui.PrimaryButton, GUILayout.Height(32)))
            {
                string script = WeaponSketch.Apply(source, weapons[index], handle, outline);
                Open = false;
                done?.Invoke(script, "Your drawing is in the code (its weapon's outline) — Save & use, then Practice to see it in your hand.");
            }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        // ------------------------------------------------------------------ tracing a photo

        void OpenPhoto()
        {
            photoMode = true;
            recent = RecentPictures();
            if (outline != null)
            {
                float top = 0f;
                foreach (var p in outline) top = Mathf.Max(top, p.x);
                length = Mathf.Clamp(top, 0.2f, 1.3f);
            }
            photoStatus = null;
        }

        void ClosePhoto()
        {
            photoMode = false;
            photo = null;
            guardPx = tipPx = null;
            edgePx = traced = null;
            if (photoTex != null) Object.Destroy(photoTex);
            photoTex = null;
        }

        void LoadPhoto(string path)
        {
            path = (path ?? "").Trim().Trim('"');
            if (path.Length == 0) return;
            var p = WeaponPhoto.Load(path, out string problem);
            if (p == null) { photoStatus = $"<color=#ff8a80>{problem}</color>"; return; }
            if (photoTex != null) Object.Destroy(photoTex);
            photo = p;
            photoTex = WeaponPhoto.Texture(p);
            guardPx = tipPx = null;
            edgePx = traced = null;
            photoStatus = null;
        }

        /// <summary>The newest pictures where a photo from a phone usually lands.</summary>
        static List<string> RecentPictures()
        {
            var found = new List<System.IO.FileInfo>();
            string home = System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile);
            var dirs = new List<string>
            {
                System.IO.Path.Combine(home, "Downloads"),
                System.Environment.GetFolderPath(System.Environment.SpecialFolder.DesktopDirectory),
                System.Environment.GetFolderPath(System.Environment.SpecialFolder.MyPictures),
            };
            try
            {
                string pics = dirs[2];
                if (System.IO.Directory.Exists(pics)) dirs.AddRange(System.IO.Directory.GetDirectories(pics));
            }
            catch (System.Exception) { }
            foreach (var dir in dirs)
            {
                try
                {
                    if (string.IsNullOrEmpty(dir) || !System.IO.Directory.Exists(dir)) continue;
                    foreach (var f in new System.IO.DirectoryInfo(dir).GetFiles())
                    {
                        string ext = f.Extension.ToLowerInvariant();
                        if (ext == ".png" || ext == ".jpg" || ext == ".jpeg") found.Add(f);
                    }
                }
                catch (System.Exception) { }
            }
            found.Sort((a, b) => b.LastWriteTime.CompareTo(a.LastWriteTime));
            var list = new List<string>();
            for (int i = 0; i < found.Count && list.Count < 8; i++) list.Add(found[i].FullName);
            return list;
        }

        Rect Fit(Rect r)
        {
            float aspect = (float)photo.width / photo.height;
            float w = r.width, h = w / aspect;
            if (h > r.height) { h = r.height; w = h * aspect; }
            return new Rect(r.x + (r.width - w) / 2f, r.y + (r.height - h) / 2f, w, h);
        }

        Vector2 PhotoToScreen(Rect r, Vector2 px) => new Vector2(r.x + px.x / photo.width * r.width, r.yMax - px.y / photo.height * r.height);

        void DrawPhoto(Rect area)
        {
            HudGui.Fill(area, new Color(0.09f, 0.1f, 0.13f));
            if (photo == null)
            {
                GUI.Label(new Rect(area.x + 20f, area.y + area.height / 2f - 40f, area.width - 40f, 80f),
                    "<color=#b9b3a6>Pick the photo of your drawing on the right.</color>", HudGui.Center);
                return;
            }
            var r = Fit(area);
            GUI.DrawTexture(r, photoTex, ScaleMode.StretchToFill);

            var e = Event.current;
            if (e.type == EventType.MouseDown && e.button == 0 && r.Contains(e.mousePosition))
            {
                var px = new Vector2((e.mousePosition.x - r.x) / r.width * photo.width, (r.yMax - e.mousePosition.y) / r.height * photo.height);
                if (guardPx == null || tipPx != null) { guardPx = px; tipPx = null; edgePx = traced = null; photoStatus = null; }
                else { tipPx = px; Retrace(); }
                e.Use();
            }

            var shown = new Color(0.4f, 1f, 0.55f);
            if (edgePx != null)
                for (int i = 0; i < edgePx.Count; i += 2)
                    Line(PhotoToScreen(r, edgePx[i]), PhotoToScreen(r, edgePx[(i + 2) % edgePx.Count]), shown, 2f);
            if (guardPx != null)
            {
                var g = PhotoToScreen(r, guardPx.Value);
                if (tipPx != null)
                {
                    var t = PhotoToScreen(r, tipPx.Value);
                    Line(g, t, new Color(1f, 0.85f, 0.3f, 0.7f), 1.5f);
                    var across = new Vector2(-(t - g).y, (t - g).x).normalized * 40f;
                    Line(g - across, g + across, new Color(1f, 0.4f, 0.3f), 2f);
                    Marker(t, new Color(1f, 0.85f, 0.3f));
                }
                Marker(g, new Color(1f, 0.4f, 0.3f));
            }
        }

        static void Marker(Vector2 at, Color color)
        {
            HudGui.Fill(new Rect(at.x - 5f, at.y - 5f, 10f, 10f), Color.black);
            HudGui.Fill(new Rect(at.x - 3.5f, at.y - 3.5f, 7f, 7f), color);
        }

        void Retrace()
        {
            if (photo == null || guardPx == null || tipPx == null) return;
            traced = WeaponPhoto.Trace(photo, guardPx.Value, tipPx.Value, length, out string problem, out edgePx);
            photoStatus = traced != null
                ? $"<color=#9fd49f>Traced</color> — the green line is what I found ({traced.Count} points on the blade). Anything below the red guard line is left to the handle."
                : $"<color=#ff8a80>{problem}</color>";
        }

        void DrawPhotoControls(Rect r)
        {
            GUILayout.BeginArea(r);
            if (photo == null)
            {
                GUILayout.Label("Draw the weapon on white paper with a dark pen or marker, photograph it from above in good light, " +
                                "and put the photo on this computer (Downloads, Pictures or the Desktop).", HudGui.Wrap);
                GUILayout.Space(6);
                GUILayout.Label("NEWEST PICTURES", HudGui.Section);
                if (recent == null || recent.Count == 0) GUILayout.Label("<size=12><color=#b9b3a6>No PNG or JPG in Downloads, Pictures or the Desktop.</color></size>", HudGui.Wrap);
                else
                    foreach (var file in recent)
                    {
                        var when = System.IO.File.GetLastWriteTime(file);
                        if (GUILayout.Button($"{System.IO.Path.GetFileName(file)}   <size=11><color=#b9b3a6>{when:dd MMM HH:mm}</color></size>", GUILayout.Height(24)))
                            LoadPhoto(file);
                    }
                if (GUILayout.Button("Look again", HudGui.Fit("Look again", 110))) recent = RecentPictures();
                GUILayout.Space(6);
                GUILayout.Label("OR ITS PATH", HudGui.Section);
                pathField = GUILayout.TextField(pathField);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Paste", HudGui.Fit("Paste", 70))) pathField = GUIUtility.systemCopyBuffer ?? "";
                if (GUILayout.Button("Open", HudGui.Fit("Open", 70))) LoadPhoto(pathField);
#if UNITY_EDITOR
                if (GUILayout.Button("Browse…", HudGui.Fit("Browse…", 90)))
                {
                    string chosen = UnityEditor.EditorUtility.OpenFilePanel("The photo of your drawing", "", "png,jpg,jpeg");
                    if (!string.IsNullOrEmpty(chosen)) LoadPhoto(chosen);
                }
#endif
                GUILayout.EndHorizontal();
            }
            else
            {
                GUILayout.Label("HOW TO TRACE", HudGui.Section);
                string step = guardPx == null || tipPx != null && traced == null && edgePx == null
                    ? "1. Click the photo where the <b>blade meets the guard</b> (the middle of the guard's top)."
                    : tipPx == null ? "2. Now click the <b>tip</b> of the blade." : "Click again to start over.";
                GUILayout.Label(step, HudGui.Wrap);
                GUILayout.Label("<size=12><color=#b9b3a6>The photo can be any way round — the guard and tip tell me which way the blade points. " +
                                "The edge on the blade's right (tip up) is its cutting edge.</color></size>", HudGui.Wrap);
                GUILayout.Space(8);
                GUILayout.Label($"BLADE LENGTH  {length:0.00} m", HudGui.Section);
                float l = GUILayout.HorizontalSlider(length, 0.2f, 1.3f);
                if (Mathf.Abs(l - length) > 0.004f) { length = Mathf.Round(l * 100f) / 100f; Retrace(); }
                GUILayout.Label("<size=12><color=#b9b3a6>dagger ~0.3 · sword ~0.85 · greatsword ~1.2</color></size>", HudGui.Wrap);
                if (GUILayout.Button("Another photo", HudGui.Fit("Another photo", 130))) { photo = null; if (photoTex != null) Object.Destroy(photoTex); photoTex = null; guardPx = tipPx = null; edgePx = traced = null; recent = RecentPictures(); }
            }
            GUILayout.Space(8);
            if (!string.IsNullOrEmpty(photoStatus)) GUILayout.Label(photoStatus, HudGui.Wrap);
            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Back to drawing", HudGui.Fit("Back to drawing", 140), GUILayout.Height(32))) ClosePhoto();
            GUI.enabled = traced != null;
            if (GUILayout.Button("Use this tracing", HudGui.PrimaryButton, GUILayout.Height(32)))
            {
                outline = traced;
                mirrored = false;
                status = $"<color=#9fd49f>Traced from your photo</color> — {outline.Count} points. Pick its handle, then use it (or draw over it).";
                ClosePhoto();
            }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }
    }
}
