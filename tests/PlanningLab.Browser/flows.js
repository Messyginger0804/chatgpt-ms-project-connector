// Run with a Playwright page already connected to a disposable local Planning Lab.
// Shared with the automated browser suite. No credentials live here.
export default async function runPlanningFlow(page) {
  const results = [];
  const check = (condition, name) => {
    if (!condition) throw new Error(name);
    results.push(name);
  };
  const review = async () => {
    await page
      .getByRole("button", { name: "Validate + refresh review", exact: true })
      .click();
    await page.waitForFunction(() =>
      document
        .getElementById("revision-status")
        .textContent.includes("validated."),
    );
  };
  const beforeExample = await page.locator("#revision-status").innerText();
  await page.locator("#example").selectOption("labor-materials");
  await page.locator("#load-example").click();
  await page.waitForFunction((previous) => {
    const status = document.getElementById("revision-status").textContent;
    return status !== previous && status.includes("validated.");
  }, beforeExample);
  await page.waitForFunction(() =>
    document.getElementById("costs").textContent.includes("575.00"),
  );
  check(
    (await page.locator("#diagram svg rect").count()) === 2,
    "Dependency topology renders two leaf tasks",
  );

  const precision = page.getByLabel("Currency decimal places", { exact: true });
  await precision.fill("");
  await precision.press("Tab");
  await page.locator("#review").click();
  await page.waitForFunction(() =>
    document.getElementById("revision-status").textContent.includes("failed"),
  );
  check(
    (await page.locator("#errors").innerText()).includes(
      "/currency/decimalPlaces",
    ),
    "Blank currency precision is rejected instead of silently becoming zero",
  );
  await precision.fill("2");
  await precision.press("Tab");
  await review();
  const lag = page.getByLabel("Dependencies row 1: Lag minutes", {
    exact: true,
  });
  await lag.fill("");
  await lag.press("Tab");
  await page.locator("#review").click();
  await page.waitForFunction(() =>
    document.getElementById("revision-status").textContent.includes("failed"),
  );
  check(
    (await page.locator("#errors").innerText()).includes(
      "/dependencies/0/lagMinutes",
    ),
    "Blank dependency lag is rejected instead of silently becoming zero",
  );
  await lag.fill("0");
  await lag.press("Tab");
  await review();

  await page.locator("#checklist input").first().check();
  const rate = page.getByLabel("Resources row 1: Hourly rate", { exact: true });
  await rate.fill("60.00");
  await rate.press("Tab");
  check(
    await page.locator("#export-reviewed").isDisabled(),
    "Editing invalidates validated export",
  );
  check(
    await page.locator("#submit-job").isDisabled(),
    "Editing invalidates simulation submission",
  );
  check(
    (await page.locator("#checklist input:checked").count()) === 0,
    "Editing clears review confirmations",
  );
  await review();
  check(
    (await page.locator("#costs").innerText()).includes("675.00"),
    "Rate editing recalculates estimates",
  );
  await page.getByLabel("Tasks row 2: Duration", { exact: true }).fill("12");
  await page.getByLabel("Tasks row 2: Duration", { exact: true }).press("Tab");
  await review();
  check(
    (await page.locator("#costs").innerText()).includes("675.00"),
    "Task duration is not substituted for assigned work",
  );

  const downloadPromise = page.waitForEvent("download");
  await page.locator("#export-reviewed").click();
  const download = await downloadPromise;
  const stream = await download.createReadStream();
  const chunks = [];
  for await (const chunk of stream) chunks.push(chunk);
  const exported = Buffer.concat(chunks).toString("utf8");
  const schedule = JSON.parse(exported);
  check(
    schedule.resources[0].hourlyRate === "60.00" &&
      schedule.tasks[1].duration.value === "12",
    "Validated JSON download contains edited rates and duration",
  );

  const originalName = await page
    .getByLabel("Project name", { exact: true })
    .inputValue();
  await page.locator("#import").setInputFiles({
    name: "broken.json",
    mimeType: "application/json",
    buffer: Buffer.from("{"),
  });
  await page.waitForFunction(() =>
    document
      .getElementById("status")
      .textContent.toLowerCase()
      .includes("json"),
  );
  check(
    (await page.getByLabel("Project name", { exact: true }).inputValue()) ===
      originalName,
    "Malformed import preserves previous draft",
  );
  await page.locator("#import").setInputFiles({
    name: "roundtrip.json",
    mimeType: "application/json",
    buffer: Buffer.from(exported),
  });
  await page.waitForFunction(() =>
    document.getElementById("status").textContent.includes("Imported draft"),
  );
  await review();
  check(
    (await page.locator("#costs").innerText()).includes("675.00"),
    "Exported draft imports and validates without losing costs",
  );

  const raw = page.locator("#raw-json");
  await page
    .locator("summary")
    .filter({ hasText: "Advanced JSON editor" })
    .click();
  schedule.dependencies[0].to = "missing";
  await raw.fill(JSON.stringify(schedule));
  check(
    await rate.isDisabled(),
    "Unapplied JSON locks form edits to prevent overwriting text",
  );
  await page.locator("#apply-json").click();
  await page.locator("#review").click();
  await page.waitForFunction(() =>
    document.getElementById("revision-status").textContent.includes("failed"),
  );
  check(
    (await page.locator("#errors").innerText()).includes("missing_reference"),
    "Invalid dependency reports field-specific semantic errors",
  );
  check(
    (await page.locator("#diagram svg").count()) === 0,
    "Invalid revisions cannot retain a stale diagram",
  );

  schedule.dependencies[0].to = "complete";
  schedule.tasks[1].name = '<img src=x onerror="window.labInjection=true">';
  await raw.fill(JSON.stringify(schedule));
  await page.locator("#apply-json").click();
  await review();
  check(
    (await page.locator("#diagram img").count()) === 0,
    "Imported names stay SVG text rather than executable HTML",
  );
  check(
    await page.evaluate(() => window.labInjection !== true),
    "No imported script or event handler executes",
  );
  const screenshotName = await page
    .getByLabel("Tasks row 2: Name", { exact: true })
    .inputValue();
  check(
    screenshotName === schedule.tasks[1].name,
    "Editor preserves literal special characters",
  );

  await page.locator("#scenario").selectOption("success");
  await page.locator("#submit-job").click();
  await page.waitForFunction(() =>
    document.getElementById("jobs").textContent.includes("succeeded"),
  );
  check(
    (await page.locator("#jobs").innerText()).includes('"isNativeMpp": false'),
    "Simulated success explicitly denies native MPP output",
  );
  const resultPromise = page.waitForEvent("download");
  await page
    .getByRole("button", { name: "Download simulation-only.json", exact: true })
    .first()
    .click();
  const resultDownload = await resultPromise;
  check(
    resultDownload.suggestedFilename() === "simulation-only.json",
    "Simulation download cannot masquerade as MPP",
  );

  await page.locator("#scenario").selectOption("timeout");
  await page.locator("#submit-job").click();
  await page.waitForFunction(() =>
    document.getElementById("jobs").textContent.includes("Cancel simulation"),
  );
  await page
    .getByRole("button", { name: "Cancel simulation", exact: true })
    .first()
    .click();
  await page.waitForFunction(() =>
    document.getElementById("jobs").textContent.includes("canceled"),
  );
  check(
    (await page.locator("#jobs").innerText()).includes("canceled"),
    "Browser can cancel a queued or running simulation",
  );

  await page.locator("#scenario").selectOption("failure");
  await page.locator("#submit-job").click();
  await page.waitForFunction(() =>
    document.getElementById("jobs").textContent.includes("failed"),
  );
  await page.locator("#scenario").selectOption("success");
  await page.locator("#submit-job").click();
  await page.waitForFunction(
    () =>
      [...document.querySelectorAll(".job h3")].filter((h) =>
        h.textContent.includes("succeeded"),
      ).length === 2,
  );
  check(true, "Worker recovers after injected failure and cancellation");

  await page.setViewportSize({ width: 390, height: 844 });
  check(
    await page.evaluate(
      () => document.documentElement.scrollWidth === innerWidth,
    ),
    "Mobile layout confines wide tables and graph to scroll containers",
  );
  await page.locator("#clear-jobs").click();
  await page.waitForFunction(() =>
    document.getElementById("jobs").textContent.includes("No simulations yet"),
  );
  check(true, "Finished simulation history clears cleanly");
  return { passed: results.length, checks: results };
}
