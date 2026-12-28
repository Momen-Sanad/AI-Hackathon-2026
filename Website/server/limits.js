/** Counts events per key in a fixed window of time. In memory: a restart forgets everything, which is fine. */
export class RateLimit {
  #counts = new Map();
  constructor(max, windowMs) { this.max = max; this.windowMs = windowMs; }

  /** Counts one event. False when the key has used up its share. */
  take(key) {
    const now = Date.now();
    let entry = this.#counts.get(key);
    if (!entry || entry.until <= now) {
      // Invented usernames must not fill the memory.
      if (this.#counts.size >= 50_000) this.#counts.delete(this.#counts.keys().next().value);
      this.#counts.delete(key);
      this.#counts.set(key, entry = { count: 0, until: now + this.windowMs });
    }
    if (entry.count >= this.max) return false;
    entry.count++;
    return true;
  }

  giveBack(key) {
    const entry = this.#counts.get(key);
    if (entry?.count > 0) entry.count--;
  }

  clear(key) { this.#counts.delete(key); }

  sweep() {
    for (const [key, entry] of this.#counts) if (entry.until <= Date.now()) this.#counts.delete(key);
  }
}

/** Runs at most `parallel` jobs at once. Returns null at once when `maxWaiting` others are waiting already. */
export function createQueue(parallel, maxWaiting) {
  let running = 0;
  const waiting = [];
  return async function run(job) {
    if (running >= parallel) {
      if (waiting.length >= maxWaiting) return null;
      await new Promise((resolve) => waiting.push(resolve)); // the one that ends hands its place over
    } else running++;
    try { return await job(); }
    finally {
      const next = waiting.shift();
      if (next) next(); else running--;
    }
  };
}

/** Runs jobs with the same key one after the other. */
export function createLocks() {
  const last = new Map();
  return {
    run(key, job) {
      const result = (last.get(key) ?? Promise.resolve()).then(job);
      const settled = result.catch(() => {}).then(() => { if (last.get(key) === settled) last.delete(key); });
      last.set(key, settled);
      return result;
    },
    idle: () => Promise.all(last.values())
  };
}
