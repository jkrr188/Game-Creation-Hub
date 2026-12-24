using UnityEngine.SceneManagement;

/// Szenen der Häuserkampf-Missionen: Assets/Spiele/haeuserkampf/<Name>.unity
public static class Schauplaetze
{
    /// null, wenn die Szene (noch) nicht im Programm steckt: Dann läuft die Mission auf der offenen Straße
    public static string Hol(string name)
    {
        string pfad = "Assets/Spiele/haeuserkampf/" + name + ".unity";
        return SceneUtility.GetBuildIndexByScenePath(pfad) >= 0 ? pfad : null;
    }
}
