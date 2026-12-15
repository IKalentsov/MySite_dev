import type { NextConfig } from "next";

const redirects = [{ source: "/", destination: "/ru", permanent: true }];

const adminHeaders = [
  { key: "Cache-Control", value: "private, no-store, max-age=0, must-revalidate" },
  { key: "X-Robots-Tag", value: "noindex, nofollow" },
];

const nextConfig: NextConfig = {
  redirects: () => Promise.resolve(redirects),
  headers: () =>
    Promise.resolve([{ source: "/admin/:path*", headers: adminHeaders }]),
};

export default nextConfig;