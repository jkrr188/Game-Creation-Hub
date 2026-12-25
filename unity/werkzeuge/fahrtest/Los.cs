/// dotnet run -c Release --project unity/werkzeuge/fahrtest [alles|feld]   Ohne Angabe: Fahrtest der Waldheide und danach das Fahrerfeld auf allen Strecken
static class Los
{
    static void Main(string[] a)
    {
        string was = a.Length > 0 ? a[0] : "alles";
        if (was != "feld") System.Console.WriteLine(Fahrtest.Lauf(new MotorradWerte()));
        FeldTest.Lauf(a.Length > 1 ? a[1] : null);
    }
}
