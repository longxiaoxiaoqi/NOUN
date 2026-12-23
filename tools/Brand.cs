using System.IO;

internal class Brand
{
    static void Main()
    {
        using (var stream = File.Create("build/NOUN.ico"))
        using (var icon = Noun.Draw.Icon())
            icon.Save(stream);
    }
}
