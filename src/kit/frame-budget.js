// Feed one sample per second. Never resize on individual frame spikes.
export function frameBudget() {
  let factor = 1,
    slow = 0,
    fast = 0,
    last = 0
  return function sample(fps, target) {
    if (!target || target === 'auto' || target !== last) {
      slow = fast = 0
      last = target
      factor = 1
      return factor
    }
    slow = fps < target * 0.91 ? slow + 1 : 0
    fast = fps >= target * 0.99 ? fast + 1 : 0
    if (slow >= 3) {
      factor = Math.max(0.72, factor - 0.07)
      slow = fast = 0
    }
    if (fast >= 12) {
      factor = Math.min(1, factor + 0.035)
      slow = fast = 0
    }
    return factor
  }
}
