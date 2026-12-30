"use client";

import { createContext, useContext, useEffect, useRef, type ReactNode, type RefObject } from "react";
import { useRouter } from "next/navigation";

import { Button } from "@mysite/ui";

// Only one editor is mounted under the protected layout at a time.
const DirtyEditor = createContext<RefObject<boolean> | null>(null);

export function AdminNavigation({ children }: { children: ReactNode }) {
  const dirty = useRef(false);
  return <DirtyEditor.Provider value={dirty}>{children}</DirtyEditor.Provider>;
}

function confirmDiscard() {
  return window.confirm("Несохранённые изменения пропадут. Уйти со страницы?");
}

export function useGuardNavigation() {
  const dirty = useContext(DirtyEditor);

  return (event: { preventDefault: () => void }) => {
    if (dirty?.current && !confirmDiscard()) {
      event.preventDefault();
    }
  };
}

function warnBeforeUnload(event: BeforeUnloadEvent) {
  event.preventDefault();
}

export function CancelEditing({ isDirty, disabled }: { isDirty: boolean; disabled: boolean }) {
  const router = useRouter();
  const dirty = useContext(DirtyEditor);

  useEffect(() => {
    if (!isDirty) return;

    if (dirty) dirty.current = true;
    window.addEventListener("beforeunload", warnBeforeUnload);
    return () => {
      if (dirty) dirty.current = false;
      window.removeEventListener("beforeunload", warnBeforeUnload);
    };
  }, [dirty, isDirty]);

  return (
    <Button
      type="button"
      variant="outline"
      disabled={disabled}
      onClick={() => {
        if (!isDirty || confirmDiscard()) router.push("/admin");
      }}
    >
      Отменить редактирование
    </Button>
  );
}
