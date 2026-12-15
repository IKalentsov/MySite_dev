export default function AdminLoading() {
  return (
    <div aria-busy="true">
      <div aria-hidden="true" className="flex flex-col gap-4">
        <div className="h-8 w-64 animate-pulse rounded bg-muted" />
        <div className="h-4 w-96 max-w-full animate-pulse rounded bg-muted" />
        <div className="mt-4 flex flex-col gap-4">
          <div className="h-28 animate-pulse rounded-lg border border-border bg-card" />
          <div className="h-28 animate-pulse rounded-lg border border-border bg-card" />
          <div className="h-28 animate-pulse rounded-lg border border-border bg-card" />
        </div>
      </div>
    </div>
  );
}