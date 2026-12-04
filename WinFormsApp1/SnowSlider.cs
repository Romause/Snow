using System.Drawing.Drawing2D;
using System.ComponentModel;

namespace WinFormsApp1;

// Ползунок в тёмном стиле: стандартный TrackBar плохо выглядит на тёмном фоне.
class SnowSlider : Control
{
    const int Pad = 10;

    int _min, _max = 100, _val;
    bool _drag;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color Accent { get; set; } = Color.FromArgb(96, 165, 250);

    public event EventHandler? ValueChanged;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Minimum
    {
        get => _min;
        set
        {
            _min = value;
            ClampValue();
            Invalidate();
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Maximum
    {
        get => _max;
        set
        {
            _max = value;
            ClampValue();
            Invalidate();
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Value
    {
        get => _val;
        set
        {
            int v = value < _min ? _min : value > _max ? _max : value;

            if (v == _val)
                return;

            _val = v;
            Invalidate();
            ValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public SnowSlider()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.UserPaint |
            ControlStyles.ResizeRedraw |
            ControlStyles.Selectable,
            true);

        TabStop = true;
        Height = 30;
        Cursor = Cursors.Hand;
    }

    void ClampValue()
    {
        if (_val < _min)
            _val = _min;

        if (_val > _max)
            _val = _max;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;

        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(BackColor);

        float cy = Height / 2f;
        float left = Pad;
        float right = Width - Pad;

        float f = _max > _min ? (_val - _min) / (float)(_max - _min) : 0f;
        float tx = left + (right - left) * f;

        using var track = new Pen(Color.FromArgb(58, 66, 86), 5f)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round
        };

        using var fill = new Pen(Accent, 5f)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round
        };

        g.DrawLine(track, left, cy, right, cy);

        if (tx > left)
            g.DrawLine(fill, left, cy, tx, cy);

        float r = Focused ? 9f : 8f;

        using var thumb = new SolidBrush(Color.White);

        g.FillEllipse(thumb, tx - r, cy - r, r * 2f, r * 2f);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);

        Focus();

        _drag = true;
        SetFromX(e.X);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);

        if (_drag)
            SetFromX(e.X);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);

        _drag = false;
    }

    void SetFromX(int x)
    {
        float f = (x - Pad) / (float)Math.Max(1, Width - Pad * 2);

        f = Math.Clamp(f, 0f, 1f);

        Value = _min + (int)Math.Round(f * (_max - _min));
    }

    protected override bool IsInputKey(Keys keyData) =>
        keyData is Keys.Left or Keys.Right or Keys.Up or Keys.Down ||
        base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);

        int step = Math.Max(1, (_max - _min) / 50);

        if (e.KeyCode is Keys.Left or Keys.Down)
        {
            Value -= step;
            e.Handled = true;
        }
        else if (e.KeyCode is Keys.Right or Keys.Up)
        {
            Value += step;
            e.Handled = true;
        }
    }

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        Invalidate();
    }

    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        Invalidate();
    }
}