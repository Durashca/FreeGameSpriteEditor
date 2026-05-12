#nullable disable

using Microsoft.Maui.Graphics;
using Microsoft.Maui.Graphics.Platform;
using SkiaSharp;
using System.Collections.ObjectModel;

using RectF = Microsoft.Maui.Graphics.RectF;
using PointF = Microsoft.Maui.Graphics.PointF;
using Color = Microsoft.Maui.Graphics.Color;
using Path = System.IO.Path;
using IImage = Microsoft.Maui.Graphics.IImage;

namespace FreeGameSpriteEditor;

public partial class MainPage : ContentPage
{
    public struct SpriteState
    {
        public float X, Y, Rotation, ScaleX, ScaleY;
    }

    public class SpritePart
    {
        public string Name { get; set; } = "";
        public string ImagePath { get; set; } = "";
        public IImage? Image { get; set; }
        public List<SpriteState> Frames { get; set; } = new();
        public float X { get; set; }
        public float Y { get; set; }
        public float Rotation { get; set; }
        public float ScaleX { get; set; } = 1;
        public float ScaleY { get; set; } = 1;
    }

    private ObservableCollection<SpritePart> sprites = new();
    private int selectedIndex = -1;
    private bool useWhiteBackground = true;

    private int frameCount = 1;
    private int currentFrame = 0;
    private int fps = 12;

    private bool isPlaying = false;
    private IDispatcherTimer playTimer;

    // Режим поворота
    private bool rotateMode = false;

    public MainPage()
    {
        InitializeComponent();
        CanvasView.Drawable = new CanvasDrawable(this);
        playTimer = Dispatcher.CreateTimer();
        playTimer.Interval = TimeSpan.FromMilliseconds(1000.0 / fps);
        playTimer.Tick += OnPlayTick;
        LayersList.ItemsSource = sprites;
        UpdateFrameSlider();
    }

    private void SyncFrameCounts()
    {
        foreach (var sprite in sprites)
        {
            while (sprite.Frames.Count < frameCount)
            {
                var last = sprite.Frames.Count > 0
                    ? sprite.Frames[^1]
                    : new SpriteState { X = sprite.X, Y = sprite.Y, Rotation = sprite.Rotation, ScaleX = sprite.ScaleX, ScaleY = sprite.ScaleY };
                sprite.Frames.Add(last);
            }
            while (sprite.Frames.Count > frameCount)
            {
                sprite.Frames.RemoveAt(sprite.Frames.Count - 1);
            }
        }
    }

    private void LoadFrame(int frameIndex)
    {
        if (frameIndex < 0 || frameIndex >= frameCount) return;
        foreach (var sprite in sprites)
        {
            if (frameIndex < sprite.Frames.Count)
            {
                var state = sprite.Frames[frameIndex];
                sprite.X = state.X;
                sprite.Y = state.Y;
                sprite.Rotation = state.Rotation;
                sprite.ScaleX = state.ScaleX;
                sprite.ScaleY = state.ScaleY;
            }
        }
        currentFrame = frameIndex;
        ShowPropertiesForSelected();
        CanvasView.Invalidate();
    }

    private void SaveCurrentFrame()
    {
        foreach (var sprite in sprites)
        {
            if (currentFrame < sprite.Frames.Count)
            {
                sprite.Frames[currentFrame] = new SpriteState
                {
                    X = sprite.X,
                    Y = sprite.Y,
                    Rotation = sprite.Rotation,
                    ScaleX = sprite.ScaleX,
                    ScaleY = sprite.ScaleY
                };
            }
        }
    }

    private void UpdateFrameSlider()
    {
        FrameSlider.Maximum = frameCount - 1;
        FrameSlider.Value = Math.Clamp(currentFrame, 0, frameCount - 1);
        FrameLabel.Text = $"Frame {currentFrame + 1}/{frameCount}";
    }

    // ---------- GraphicsView Drawable ----------
    public class CanvasDrawable : IDrawable
    {
        private readonly MainPage page;
        public CanvasDrawable(MainPage p) => page = p;

        public void Draw(ICanvas canvas, RectF dirtyRect)
        {
            if (page.useWhiteBackground)
            {
                canvas.FillColor = Colors.White;
                canvas.FillRectangle(0, 0, dirtyRect.Width, dirtyRect.Height);
            }
            else
            {
                canvas.FillColor = Color.FromRgba(200, 200, 200, 255);
                canvas.FillRectangle(0, 0, dirtyRect.Width, dirtyRect.Height);
                canvas.FillColor = Colors.White;
                float cell = 20;
                for (float x = 0; x < dirtyRect.Width; x += cell)
                    for (float y = 0; y < dirtyRect.Height; y += cell)
                        if ((int)(x / cell + y / cell) % 2 == 0)
                            canvas.FillRectangle(x, y, cell, cell);
            }

            foreach (var sprite in page.sprites)
            {
                if (sprite.Image == null) continue;
                canvas.SaveState();
                canvas.Translate(sprite.X, sprite.Y);
                canvas.Rotate(sprite.Rotation);
                canvas.Scale(sprite.ScaleX, sprite.ScaleY);
                float iw = sprite.Image.Width;
                float ih = sprite.Image.Height;
                canvas.DrawImage(sprite.Image, -iw / 2, -ih / 2, iw, ih);
                canvas.RestoreState();
            }

            if (page.selectedIndex >= 0 && page.selectedIndex < page.sprites.Count)
            {
                var sel = page.sprites[page.selectedIndex];
                canvas.StrokeColor = Colors.Cyan;
                canvas.StrokeSize = 2;
                canvas.DrawEllipse(sel.X - 10, sel.Y - 10, 20, 20);
            }
        }
    }

    // ---------- Кнопки ----------
    private async void OnAddSprite(object sender, EventArgs e)
    {
        var result = await FilePicker.PickAsync(new PickOptions { FileTypes = FilePickerFileType.Images });
        if (result == null) return;

        string localFolder = FileSystem.AppDataDirectory;
        string destPath = Path.Combine(localFolder, result.FileName);
        using (var sourceStream = await result.OpenReadAsync())
        using (var destStream = File.Create(destPath))
            await sourceStream.CopyToAsync(destStream);

        using var imgStream = File.OpenRead(destPath);
        var image = PlatformImage.FromStream(imgStream);

        var sprite = new SpritePart
        {
            Name = result.FileName,
            ImagePath = destPath,
            Image = image,
            X = 200,
            Y = 200,
            Rotation = 0,
            ScaleX = 1,
            ScaleY = 1
        };

        var defaultState = new SpriteState { X = 200, Y = 200, Rotation = 0, ScaleX = 1, ScaleY = 1 };
        for (int i = 0; i < frameCount; i++)
            sprite.Frames.Add(defaultState);

        sprites.Add(sprite);
        CanvasView.Invalidate();
    }

    private void OnToggleBackground(object sender, EventArgs e) { useWhiteBackground = !useWhiteBackground; CanvasView.Invalidate(); }

    private void OnPlay(object sender, EventArgs e)
    {
        if (sprites.Count == 0 || frameCount == 0) return;
        SaveCurrentFrame();
        if (!int.TryParse(FpsEntry.Text, out fps) || fps < 1) fps = 12;
        playTimer.Interval = TimeSpan.FromMilliseconds(1000.0 / fps);
        isPlaying = true;
        currentFrame = 0;
        LoadFrame(0);
        playTimer.Start();
    }

    private void OnPause(object sender, EventArgs e)
    {
        isPlaying = false;
        playTimer.Stop();
    }

    private void OnPlayTick(object sender, EventArgs e)
    {
        if (!isPlaying || frameCount == 0) return;
        currentFrame++;
        if (currentFrame >= frameCount)
            currentFrame = 0;
        LoadFrame(currentFrame);
        UpdateFrameSlider();
        CanvasView.Invalidate();
    }

    private void OnAddFrame(object sender, EventArgs e)
    {
        SaveCurrentFrame();
        frameCount++;
        SyncFrameCounts();
        currentFrame = frameCount - 1;
        LoadFrame(currentFrame);
        UpdateFrameSlider();
        CanvasView.Invalidate();
    }

    private void OnDelFrame(object sender, EventArgs e)
    {
        if (frameCount <= 1) return;
        foreach (var sprite in sprites)
        {
            if (currentFrame < sprite.Frames.Count)
                sprite.Frames.RemoveAt(currentFrame);
        }
        frameCount--;
        if (currentFrame >= frameCount) currentFrame = frameCount - 1;
        UpdateFrameSlider();
        LoadFrame(currentFrame);
        CanvasView.Invalidate();
    }

    private void OnPrevFrame(object sender, EventArgs e)
    {
        if (!isPlaying && frameCount > 0)
        {
            SaveCurrentFrame();
            currentFrame = (currentFrame - 1 + frameCount) % frameCount;
            LoadFrame(currentFrame);
            UpdateFrameSlider();
            CanvasView.Invalidate();
        }
    }

    private void OnNextFrame(object sender, EventArgs e)
    {
        if (!isPlaying && frameCount > 0)
        {
            SaveCurrentFrame();
            currentFrame = (currentFrame + 1) % frameCount;
            LoadFrame(currentFrame);
            UpdateFrameSlider();
            CanvasView.Invalidate();
        }
    }

    private void OnFrameSliderChanged(object sender, ValueChangedEventArgs e)
    {
        if (!isPlaying && frameCount > 0)
        {
            int newFrame = (int)Math.Round(e.NewValue);
            if (newFrame != currentFrame)
            {
                SaveCurrentFrame();
                LoadFrame(newFrame);
                UpdateFrameSlider();
                CanvasView.Invalidate();
            }
        }
    }

    // ---------- Режим поворота ----------
    private void OnToggleRotateMode(object sender, EventArgs e)
    {
        rotateMode = !rotateMode;
        RotateModeBtn.Text = rotateMode ? "↻ Rotate On" : "↻ Rotate Off";
        RotateModeBtn.BackgroundColor = rotateMode ? Colors.LightGreen : Colors.LightGray;
    }

    // ---------- Касания на холсте ----------
    private void OnCanvasStartInteraction(object sender, TouchEventArgs e)
    {
        PointF point = e.Touches[0];
        selectedIndex = -1;
        for (int i = sprites.Count - 1; i >= 0; i--)
        {
            var s = sprites[i];
            float dist = MathF.Sqrt(MathF.Pow(point.X - s.X, 2) + MathF.Pow(point.Y - s.Y, 2));
            if (dist < 30)
            {
                selectedIndex = i;
                break;
            }
        }
        if (selectedIndex >= 0)
            LayersList.SelectedItem = sprites[selectedIndex];
        else
            LayersList.SelectedItem = null;
        ShowPropertiesForSelected();
        CanvasView.Invalidate();
    }

    private void OnCanvasDragInteraction(object sender, TouchEventArgs e)
    {
        if (selectedIndex < 0) return;
        PointF point = e.Touches[0];
        var sprite = sprites[selectedIndex];

        if (rotateMode)
        {
            // Поворот: вычисляем угол от центра спрайта к точке касания
            float dx = point.X - sprite.X;
            float dy = point.Y - sprite.Y;
            float angleRad = MathF.Atan2(dy, dx);
            float angleDeg = angleRad * (180f / MathF.PI);
            sprite.Rotation = angleDeg;
        }
        else
        {
            sprite.X = point.X;
            sprite.Y = point.Y;
        }

        ShowPropertiesForSelected();
        CanvasView.Invalidate();
    }

    private void OnCanvasEndInteraction(object sender, TouchEventArgs e)
    {
        if (selectedIndex >= 0)
        {
            var s = sprites[selectedIndex];
            if (currentFrame < s.Frames.Count)
            {
                s.Frames[currentFrame] = new SpriteState { X = s.X, Y = s.Y, Rotation = s.Rotation, ScaleX = s.ScaleX, ScaleY = s.ScaleY };
            }
        }
    }

    private void OnDeleteSprite(object sender, EventArgs e)
    {
        if (selectedIndex >= 0)
        {
            sprites.RemoveAt(selectedIndex);
            selectedIndex = -1;
            LayersList.SelectedItem = null;
            ShowPropertiesForSelected();
            CanvasView.Invalidate();
        }
    }

    private void OnLayerSelected(object sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is SpritePart sel)
            selectedIndex = sprites.IndexOf(sel);
        else
            selectedIndex = -1;
        ShowPropertiesForSelected();
        CanvasView.Invalidate();
    }

    private void OnDeleteLayerButton(object sender, EventArgs e)
    {
        if (sender is Button btn && btn.CommandParameter is SpritePart s)
        {
            int idx = sprites.IndexOf(s);
            if (idx >= 0)
            {
                sprites.RemoveAt(idx);
                if (selectedIndex == idx) selectedIndex = -1;
                else if (selectedIndex > idx) selectedIndex--;
                LayersList.SelectedItem = null;
                ShowPropertiesForSelected();
                CanvasView.Invalidate();
            }
        }
    }

    // ---------- Свойства ----------
    private void ShowPropertiesForSelected()
    {
        bool show = selectedIndex >= 0;
        PropertiesPanel.IsVisible = show;
        if (show)
        {
            var s = sprites[selectedIndex];
            PropX.Text = s.X.ToString("F0");
            PropY.Text = s.Y.ToString("F0");
            PropRot.Text = s.Rotation.ToString("F1");
            PropScale.Text = s.ScaleX.ToString("F2");
        }
    }

    private void OnApplyProperties(object sender, EventArgs e)
    {
        if (selectedIndex < 0) return;
        var s = sprites[selectedIndex];
        if (float.TryParse(PropX.Text, out float x)) s.X = x;
        if (float.TryParse(PropY.Text, out float y)) s.Y = y;
        if (float.TryParse(PropRot.Text, out float r)) s.Rotation = r;
        if (float.TryParse(PropScale.Text, out float sc)) { s.ScaleX = sc; s.ScaleY = sc; }
        if (currentFrame < s.Frames.Count)
            s.Frames[currentFrame] = new SpriteState { X = s.X, Y = s.Y, Rotation = s.Rotation, ScaleX = s.ScaleX, ScaleY = s.ScaleY };
        CanvasView.Invalidate();
    }

    // ---------- Экспорт ----------
    private async void OnExport(object sender, EventArgs e)
    {
        if (sprites.Count == 0 || frameCount == 0) return;

        string folder = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        string exportDir = Path.Combine(folder, "SpriteExport");
        Directory.CreateDirectory(exportDir);

        float w = (float)CanvasView.Width > 0 ? (float)CanvasView.Width : 400;
        float h = (float)CanvasView.Height > 0 ? (float)CanvasView.Height : 400;

        var savedStates = new Dictionary<SpritePart, SpriteState>();
        foreach (var s in sprites)
            savedStates[s] = new SpriteState { X = s.X, Y = s.Y, Rotation = s.Rotation, ScaleX = s.ScaleX, ScaleY = s.ScaleY };

        for (int f = 0; f < frameCount; f++)
        {
            foreach (var sprite in sprites)
            {
                if (f < sprite.Frames.Count)
                {
                    var st = sprite.Frames[f];
                    sprite.X = st.X; sprite.Y = st.Y;
                    sprite.Rotation = st.Rotation; sprite.ScaleX = st.ScaleX; sprite.ScaleY = st.ScaleY;
                }
            }

            using var bitmap = new SKBitmap((int)w, (int)h);
            using var canvas = new SKCanvas(bitmap);
            canvas.Clear(useWhiteBackground ? SKColors.White : SKColors.Transparent);

            foreach (var sprite in sprites)
            {
                if (string.IsNullOrEmpty(sprite.ImagePath)) continue;
                using var skBitmap = SKBitmap.Decode(sprite.ImagePath);
                if (skBitmap == null) continue;

                canvas.Save();
                canvas.Translate(sprite.X, sprite.Y);
                canvas.RotateDegrees(sprite.Rotation);
                canvas.Scale(sprite.ScaleX, sprite.ScaleY);
                canvas.DrawBitmap(skBitmap, -skBitmap.Width / 2, -skBitmap.Height / 2);
                canvas.Restore();
            }

            using var image = SKImage.FromBitmap(bitmap);
            using var data = image.Encode(SKEncodedImageFormat.Png, 100);
            string filePath = Path.Combine(exportDir, $"frame_{f:D4}.png");
            using var fs = File.OpenWrite(filePath);
            data.SaveTo(fs);
        }

        foreach (var s in sprites)
            if (savedStates.TryGetValue(s, out var st))
            {
                s.X = st.X; s.Y = st.Y; s.Rotation = st.Rotation; s.ScaleX = st.ScaleX; s.ScaleY = st.ScaleY;
            }
        LoadFrame(currentFrame);

        await DisplayAlertAsync("Export", $"Frames saved to {exportDir}", "OK");
    }
}