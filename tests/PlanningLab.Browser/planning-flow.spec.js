import { expect, test } from "@playwright/test";
import runPlanningFlow from "./flows.js";

test("complete editor, import/export, review, diagram and simulated-worker workflow", async ({
  page,
}) => {
  await page.goto(`/#access=${process.env.PLANNING_LAB_TOKEN}`);
  await expect(page.locator("#revision-status")).toContainText("validated.");
  const result = await runPlanningFlow(page);
  expect(result.passed).toBe(23);
});
