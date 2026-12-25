using UnityEngine;

/// Leuchtkanten der Funkinsel, nur im Stil Neon: Steg in Pink, Dachkanten der drei Schuppen in Türkis. Maße wie in InselBau und InselTeile
public static class NachtflutNeon
{
    public static void Baue(Transform welt)
    {
        int schuppen = 0;
        bool steg = false;
        foreach (var t in welt.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "Steg")
            {
                const float X0 = -2.9f, X1 = -1, Z0 = -30.4f, Z1 = -35.3f, Y = .115f;
                new StilNeon.Kanten().Linie(new[] { new Vector3(X0, Y, Z0), new Vector3(X0, Y, Z1) }, false, .09f, .09f)
                    .Linie(new[] { new Vector3(X1, Y, Z0), new Vector3(X1, Y, Z1) }, false, .09f, .09f)
                    .Linie(new[] { new Vector3(X0, Y, Z1), new Vector3(X1, Y, Z1) }, false, .09f, .09f).Fertig(t, "Leuchtkante", StilNeon.PINK);
                steg = true;
            }
            if (!t.name.StartsWith("Schuppen b")) continue; // b1 bis b3. „Schuppen am Weg“ ist nur ein Blickpunkt für Fotos
            // Das Blechdach steigt nach vorn um 3,5 Grad
            const float X = 2.72f, HINTEN = -2.31f, VORN = 2.41f, TIEF = 2.63f, HOCH = 2.92f;
            new StilNeon.Kanten().Rahmen(new(-X, TIEF, HINTEN), new(-X, HOCH, VORN), new(X, HOCH, VORN), new(X, TIEF, HINTEN), .09f, .09f).Fertig(t, "Leuchtkante", StilNeon.TUERKIS);
            schuppen++;
        }
        if (!steg || schuppen != 3) Debug.LogWarning($"NEON Nachtflut: Steg {steg}, {schuppen} von 3 Schuppen gefunden");
    }
}
