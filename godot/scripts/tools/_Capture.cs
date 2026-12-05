using Godot;

public partial class _Capture : Node
{
    private int _frame;

    public override void _Ready()
    {
        AddChild(ResourceLoader.Load<PackedScene>("res://scenes/Main.tscn").Instantiate());
    }

    public override void _Process(double delta)
    {
        _frame++;
        if (_frame == 150)
        {
            string path = "/tmp/opencode/shot_before.png";
            foreach (string arg in OS.GetCmdlineUserArgs())
                if (arg.StartsWith("--shot=")) path = arg["--shot=".Length..];
            GetViewport().GetTexture().GetImage().SavePng(path);
            GD.Print("saved ", path);
            GetTree().Quit();
        }
    }
}
