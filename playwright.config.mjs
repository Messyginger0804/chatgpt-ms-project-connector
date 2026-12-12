import { randomBytes } from "node:crypto";
import net from "node:net";
import { defineConfig } from "@playwright/test";

async function freePort() {
  const server = net.createServer();
  await new Promise((resolve, reject) => {
    server.once("error", reject);
    server.listen(0, "0.0.0.0", resolve);
  });
  const port = server.address().port;
  await new Promise((resolve) => server.close(resolve));
  return port;
}

const port = process.env.PLANNING_LAB_TEST_PORT || String(await freePort());
const token = process.env.PLANNING_LAB_TOKEN || randomBytes(32).toString("hex");
process.env.PLANNING_LAB_TEST_PORT = port;
process.env.PLANNING_LAB_TOKEN = token;
const baseURL = `http://127.0.0.1:${port}`;

export default defineConfig({
  testDir: "./tests/PlanningLab.Browser",
  testMatch: "*.spec.js",
  workers: 1,
  timeout: 30000,
  use: { baseURL, browserName: "chromium", trace: "off", video: "off" },
  webServer: {
    command: `node scripts/start-browser-test-server.mjs ${port}`,
    url: baseURL,
    reuseExistingServer: false,
    timeout: 120000,
    env: { PLANNING_LAB_TOKEN: token },
  },
});
