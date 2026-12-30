export function connection(binding, suite, id, password) {
  const port = Number(/^127\.0\.0\.1:(\d+)$/.exec(binding)?.[1]);
  if (!(port > 5433 && port <= 65535)) {
    throw new Error("Missing or unsafe Docker port binding");
  }
  return `Host=127.0.0.1;Port=${port};Database=mysite_${suite}_${id};Username=postgres;Password=${password}`;
}
