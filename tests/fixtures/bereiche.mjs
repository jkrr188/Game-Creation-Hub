// Browser-Tests: welcher Reiter in welchem Bereich steht (Soll zu BEREICHE in src/hub/bereiche.js) und wie man hinkommt.
export const BEREICHE = { spielen: ['tab-spiel', 'tab-tasten'], bauen: ['tab-werte', 'tab-fertig'], aussehen: ['tab-ansicht', 'tab-assets'], mehr: ['tab-system'] }
// Wie ein Mensch: erst den Bereich oben, dann den Reiter (ein einzelner Reiter hat keine Reiterleiste)
export async function zeige(page, id) {
  const [b, tabs] = Object.entries(BEREICHE).find(([, t]) => t.includes(id)), k = `#areas [data-area=${b}]`
  if (await page.getAttribute(k, 'aria-pressed') !== 'true') await page.click(k)
  // Handy: „Spielen“ schließt die Schublade (dann wird gespielt), der Werkstatt-Knopf holt sie zurück
  if (await page.evaluate(() => innerWidth <= 900 && !document.getElementById('side').classList.contains('open'))) { await page.click('#panelBtn'); await page.waitForTimeout(300) }
  // Handy ohne Tastatur: „Tasten“ fehlt, dann hat „Spielen“ nur einen Reiter und keine Reiterleiste
  if (await page.locator('#side [role=tab]:not([hidden])').count() > 1) await page.click('#' + id)
}
