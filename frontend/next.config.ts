import type { NextConfig } from "next";

const isProd = process.env.NODE_ENV === "production";

// Strip trailing path from API URL so CSP connect-src gets just the origin
const rawApiUrl = process.env.NEXT_PUBLIC_API_URL || "http://localhost:5000/api";
const apiOrigin = rawApiUrl.replace(/\/api.*$/, ""); // → "http://localhost:5000"
const devOrigins = isProd ? "" : `${apiOrigin} https://localhost:5001 http://127.0.0.1:5000`;
const connectSrc = `connect-src 'self' ${devOrigins}`.trim();

const securityHeaders = [
  { key: "X-Content-Type-Options", value: "nosniff" },
  { key: "X-Frame-Options", value: "DENY" },
  { key: "X-XSS-Protection", value: "0" },
  { key: "Referrer-Policy", value: "strict-origin-when-cross-origin" },
  { key: "Permissions-Policy", value: "camera=(self), microphone=(), geolocation=()" },
  {
    key: "Content-Security-Policy",
    value: `default-src 'self'; script-src 'self' 'unsafe-eval' 'unsafe-inline'; style-src 'self' 'unsafe-inline'; img-src 'self' data: blob:; font-src 'self' data:; ${connectSrc}`
  }
];

const isTest = process.env.TEST_FRONTEND === "true" || process.env.PORT === "3001";

const nextConfig: NextConfig = {
  distDir: isTest ? ".next-test" : ".next",
  async headers() {
    return [
      {
        source: "/:path*",
        headers: securityHeaders,
      },
    ];
  },

  // Dev proxy: browser calls /api/* → backend at localhost:5000/api/*
  // Eliminates CORS in development (browser sees same-origin request)
  async rewrites() {
    if (isProd) return [];
    return [
      {
        source: "/api/:path*",
        destination: `${apiOrigin}/api/:path*`,
      },
    ];
  },
};

export default nextConfig;
