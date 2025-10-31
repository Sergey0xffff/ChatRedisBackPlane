/// <reference types="vitest" />
import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";

export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    open: true,
    proxy: {
    //   "/chat": {
  //     target: "http://localhost:5000", // ASP.NET Core backend
  //     ws: true,                        // enable WebSocket proxying
    //     changeOrigin: true,
    //     secure: false,
    //   },
    },
  },
  build: {
    outDir: "dist",
  },
  test: {
    globals: true,
    environment: "jsdom",
    setupFiles: "./src/test/setup.ts",
  },
});
