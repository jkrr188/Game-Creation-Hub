// Browser-Tests: welcher Reiter in welchem Bereich steht (Soll zu BEREICHE in src/hub/bereiche.js) und wie man hinkommt.
export const BEREICHE = { spielen: ['tab-spiel', 'tab-tasten'], bauen: ['tab-werte', 'tab-fertig'], aussehen: ['tab-ansicht', 'tab-assets'], mehr: ['tab-system'] }
// Wie ein Mensch: erst den Bereich oben, dann den Reiter (ein einzelner Reiter hat keine Reiterleiste)
export async function zeige(page, id) {
  const [b, tabs] = Object.entries(BEREICHE).find(([, t]) => t.includes(id)), k = `#areas [data-area=${b}]`
  if (await page.getAttribute(k, 'aria-pressed') !== 'true') await page.click(k)
  if (tabs.length > 1) await page.click('#' + id)
}
