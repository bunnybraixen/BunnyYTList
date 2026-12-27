import { useEffect, useState } from "react";

// Like useState, but it survives a reload. iOS often reloads apps that were in the background.
// Use it only in components that render after the first load, because the server has no storage.
export function useStoredState<T>(key: string, initial: T, storage: Storage = localStorage) {
  const [value, setValue] = useState<T>(() => {
    try {
      const saved = storage.getItem(key);
      return saved ? (JSON.parse(saved) as T) : initial;
    } catch {
      return initial;
    }
  });

  useEffect(() => {
    try {
      storage.setItem(key, JSON.stringify(value));
    } catch {
      // Storage is full or blocked: the app still works, it just forgets on reload.
    }
  }, [key, value, storage]);

  return [value, setValue] as const;
}
