namespace Sternensprung
{
    /// Spielgefühl, Zahlen aus src/kit/huepf/data.js (HERO, CAM, WORLD). Die Regler ändern sie sofort
    public sealed class HeldWerte
    {
        public float speed = 8, accel = 70, luft = .65f, sprung = 2.6f, doppelHoehe = 1.9f;
        public bool doppel = true, wandsprung = true, stampfer = true;
        public float schwerkraft = 34, fallMul = 1.55f, maxFall = 34, gnade = .12f, puffer = .14f, dash = 17, dashZeit = .17f;
        public float abstand = 7.5f, hoehe = 2.6f, nachfuehren = .55f, sicht = 62;
        public float plattformTempo = 1;
        public bool gefahren = true;

        /// Zählt der Lauf als Bestzeit? Kamera-Regler sind frei, alles andere muss auf Standard stehen
        public bool Wertung()
        {
            var n = new HeldWerte();
            return Gleich(speed, n.speed) && Gleich(accel, n.accel) && Gleich(luft, n.luft) && Gleich(sprung, n.sprung) && doppel
                && Gleich(schwerkraft, n.schwerkraft) && Gleich(gnade, n.gnade) && Gleich(dash, n.dash) && Gleich(plattformTempo, 1) && gefahren;
        }
        static bool Gleich(float a, float b) => a - b < .001f && b - a < .001f;
    }
}
