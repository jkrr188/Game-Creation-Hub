// Spielwerk-App: winzige Schnittstelle für den Hub (kein Node-Zugriff für die Seite).
'use strict'
const { contextBridge, ipcRenderer } = require('electron')
let info = null
try { info = ipcRenderer.sendSync('spielwerk:info') } catch { }
if (info) {
  contextBridge.exposeInMainWorld('spielwerkApp', Object.freeze({
    ...info,
    gpuStatus: () => ipcRenderer.invoke('spielwerk:gpu'),
    ready: () => ipcRenderer.send('spielwerk:ready'), // Lebenszeichen: Seite hat gezeichnet
    setGpuMode: mode => ipcRenderer.invoke('spielwerk:gpu-mode', mode === 'full' ? 'full' : 'safe'), // App startet neu
  }))
}
