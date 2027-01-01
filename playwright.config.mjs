import { defineConfig } from "@playwright/test";
const port = Number(process.env.CHECK_PORT || "6220");
if (!Number.isInteger(port) || port < 1024 || port > 65535)
  throw new Error("Invalid local port");
export default defineConfig({
  testDir: "./e2e",
  timeout: 40000,
  workers: 1,
  reporter: "list",
  use: {
    baseURL: "http://127.0.0.1:" + port,
    viewport: { width: 1440, height: 960 },
    locale: "en-US",
    reducedMotion: "reduce",
    screenshot: "only-on-failure",
    launchOptions: {
      executablePath: process.env.PLAYWRIGHT_CHROMIUM_EXECUTABLE_PATH,
    },
  },
});
