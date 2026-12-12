import { expect, test } from "@playwright/test";

const authorization = () => ({
  Authorization: `Bearer ${process.env.PLANNING_LAB_TOKEN}`,
});

test.beforeEach(async ({ page }, testInfo) => {
  if (testInfo.tags.includes("@connection")) {
    await page.goto("/");
  } else {
    await page.goto(`/#access=${process.env.PLANNING_LAB_TOKEN}`);
    await expect(page.locator("#revision-status")).toContainText("validated.");
  }
});

test("connection submits are single-flight and cannot replace an open draft", {
  tag: "@connection",
}, async ({ page }) => {
  let release;
  const gate = new Promise((resolve) => {
    release = resolve;
  });
  let began;
  const started = new Promise((resolve) => {
    began = resolve;
  });
  let attempts = 0;
  await page.route("**/api/examples/labor-materials", async (route) => {
    attempts++;
    began();
    await gate;
    await route.continue();
  });
  const access = page.getByLabel("Local access code", { exact: true });
  const button = page.getByRole("button", { name: "Connect", exact: true });
  await access.fill(process.env.PLANNING_LAB_TOKEN);
  await page.locator("#connect-form").evaluate((form) => {
    form.requestSubmit();
    form.requestSubmit();
  });
  await started;
  try {
    await expect(access).toBeDisabled();
    await expect(button).toBeDisabled();
  } finally {
    release();
  }
  await expect(page.locator("#jobs")).toContainText("No simulations yet.");
  expect(attempts).toBe(1);
  const name = page.getByLabel("Tasks row 2: Name", { exact: true });
  await name.fill("KEEP CONNECTED DRAFT");
  // Even a stale/programmatic submit must not reconnect after opening a draft.
  await page.locator("#connect-form").evaluate((form) => {
    form.dispatchEvent(new Event("submit", { cancelable: true }));
  });
  await expect(name).toHaveValue("KEEP CONNECTED DRAFT");
  expect((await exportedDraft(page)).tasks[1].name).toBe(
    "KEEP CONNECTED DRAFT",
  );
  expect(attempts).toBe(1);
});

test("connection failure leaves the form retryable", {
  tag: "@connection",
}, async ({ page }) => {
  let attempts = 0;
  await page.route("**/api/examples/labor-materials", async (route) => {
    if (++attempts === 1) await route.fulfill({ status: 401, body: "" });
    else await route.continue();
  });
  const access = page.getByLabel("Local access code", { exact: true });
  const button = page.getByRole("button", { name: "Connect", exact: true });
  await access.fill(process.env.PLANNING_LAB_TOKEN);
  await button.click();
  await expect(page.locator("#status")).toContainText("401");
  await expect(access).toBeEnabled();
  await expect(button).toBeEnabled();
  await button.click();
  await expect(page.locator("#revision-status")).toContainText("validated.");
  expect(attempts).toBe(2);
});

async function fixture(request) {
  const response = await request.get("/api/examples/labor-materials", {
    headers: authorization(),
  });
  return response.text();
}

async function exportedDraft(page) {
  const pending = page.waitForEvent("download");
  await page.locator("#export-draft").click();
  const stream = await (await pending).createReadStream();
  const chunks = [];
  for await (const chunk of stream) chunks.push(chunk);
  return JSON.parse(Buffer.concat(chunks).toString("utf8"));
}

for (const { label, value, read } of [
  {
    label: "Tasks row 2: Name",
    value: "FOCUSED TASK EDIT",
    read: (schedule) => schedule.tasks[1].name,
  },
  {
    label: "Dependencies row 1: Lag minutes",
    value: "15",
    read: (schedule) => schedule.dependencies[0].lagMinutes,
  },
]) {
  test(`focused input immediately invalidates acceptance: ${label}`, async ({
    page,
  }) => {
    const previous = Number(
      (await page.locator("#revision-status").textContent()).match(
        /Revision (\d+)/,
      )[1],
    );
    await page.locator("#checklist input").first().check();
    const field = page.getByLabel(label, { exact: true });
    await field.fill(value);
    await expect(field).toBeFocused();
    for (const id of ["export-reviewed", "export-html", "submit-job"])
      await expect(page.locator(`#${id}`)).toBeDisabled();
    await expect(page.locator("#checklist input:checked")).toHaveCount(0);
    await expect(page.locator("#diagram svg")).toHaveCount(0);
    expect(
      String(read(JSON.parse(await page.locator("#raw-json").inputValue()))),
    ).toBe(value);
    await field.press("Tab");
    await page.locator("#review").click();
    await expect(page.locator("#revision-status")).toContainText(
      `Revision ${previous + 1} validated.`,
    );
    expect(String(read(await exportedDraft(page)))).toBe(value);
  });
}

test("select and checkbox edits still update once and rebuild kind-specific fields", async ({
  page,
}) => {
  const previous = Number(
    (await page.locator("#revision-status").textContent()).match(
      /Revision (\d+)/,
    )[1],
  );
  const kind = page.getByLabel("Tasks row 2: Kind", { exact: true });
  await kind.selectOption("milestone");
  await expect(
    page.getByLabel("Tasks row 2: Duration", { exact: true }),
  ).toHaveCount(0);
  await kind.selectOption("task");
  await expect(
    page.getByLabel("Tasks row 2: Duration", { exact: true }),
  ).toHaveValue("1");
  await page.getByLabel("Tasks row 2: Effort driven", { exact: true }).check();
  await page
    .getByLabel("Tasks row 2: Task type", { exact: true })
    .selectOption("fixedWork");
  await page.locator("#review").click();
  await expect(page.locator("#revision-status")).toContainText(
    `Revision ${previous + 4} validated.`,
  );
  const task = (await exportedDraft(page)).tasks[1];
  expect(task.kind).toBe("task");
  expect(task.taskType).toBe("fixedWork");
  expect(task.effortDriven).toBe(true);
});

test("duplicate rates are rejected before file import normalization", async ({
  page,
  request,
}) => {
  const original = await fixture(request);
  const ambiguous = original.replace(
    '"hourlyRate": "50.00"',
    '"hourlyRate": "50.00", "hourlyRate": "0.00"',
  );
  expect(ambiguous).not.toBe(original);
  const direct = await request.post("/api/review", {
    headers: authorization(),
    data: ambiguous,
  });
  expect(direct.status()).toBe(422);
  await page
    .getByLabel("Project name", { exact: true })
    .fill("Keep this draft");
  await page.getByLabel("Project name", { exact: true }).press("Tab");
  await page.locator("#import").setInputFiles({
    name: "ambiguous.json",
    mimeType: "application/json",
    buffer: Buffer.from(ambiguous),
  });
  await expect(page.locator("#status")).toContainText("duplicate_property");
  await expect(page.getByLabel("Project name", { exact: true })).toHaveValue(
    "Keep this draft",
  );
});

test("duplicate rates stay unapplied in the advanced editor", async ({
  page,
  request,
}) => {
  const ambiguous = (await fixture(request)).replace(
    '"hourlyRate": "50.00"',
    '"hourlyRate": "50.00", "hourlyRate": "0.00"',
  );
  await page.getByText("Advanced JSON editor", { exact: false }).click();
  await page.locator("#raw-json").fill(ambiguous);
  await page.locator("#apply-json").click();
  await expect(page.locator("#status")).toContainText("duplicate_property");
  await expect(
    page.getByLabel("Resources row 1: Hourly rate", { exact: true }),
  ).toHaveValue("50.00");
  await expect(page.locator("#export-reviewed")).toBeDisabled();
  await expect(page.locator("#raw-json")).toHaveValue(ambiguous);
});

test("semantic errors remain editable rather than blocking import", async ({
  page,
  request,
}) => {
  const schedule = JSON.parse(await fixture(request));
  schedule.dependencies[0].to = "missing";
  await page.locator("#import").setInputFiles({
    name: "repairable.json",
    mimeType: "application/json",
    buffer: Buffer.from(JSON.stringify(schedule)),
  });
  await expect(page.locator("#status")).toContainText("Imported draft");
  await page.locator("#review").click();
  await expect(page.locator("#errors")).toContainText("missing_reference");
  await expect(
    page.getByLabel("Dependencies row 1: To ID", { exact: true }),
  ).toBeEnabled();
});

test("a delayed example cannot overwrite a focused task edit", async ({
  page,
}) => {
  let release;
  const gate = new Promise((resolve) => {
    release = resolve;
  });
  let began;
  const started = new Promise((resolve) => {
    began = resolve;
  });
  await page.route("**/api/examples/basic", async (route) => {
    began();
    await gate;
    await route.continue();
  });
  await page.locator("#example").selectOption("basic");
  await page.locator("#load-example").click();
  await started;
  const name = page.getByLabel("Tasks row 2: Name", { exact: true });
  await name.fill("KEEP MY NEW EDIT");
  await expect(name).toBeFocused();
  release();
  await expect(page.locator("#status")).toContainText("Newer edits");
  await expect(name).toHaveValue("KEEP MY NEW EDIT");
  expect((await exportedDraft(page)).tasks[1].name).toBe("KEEP MY NEW EDIT");
});

test("a pending file inspection cannot overwrite a focused task edit", async ({
  page,
  request,
}) => {
  let release;
  const gate = new Promise((resolve) => {
    release = resolve;
  });
  let began;
  const started = new Promise((resolve) => {
    began = resolve;
  });
  await page.route("**/api/inspect", async (route) => {
    began();
    await gate;
    await route.continue();
  });
  await page.locator("#import").setInputFiles({
    name: "incoming.json",
    mimeType: "application/json",
    buffer: Buffer.from(await fixture(request)),
  });
  await started;
  const name = page.getByLabel("Tasks row 2: Name", { exact: true });
  await name.fill("EDIT WHILE IMPORTING");
  await expect(name).toBeFocused();
  release();
  await expect(page.locator("#status")).toContainText("Newer edits");
  await expect(name).toHaveValue("EDIT WHILE IMPORTING");
  expect((await exportedDraft(page)).tasks[1].name).toBe(
    "EDIT WHILE IMPORTING",
  );
});

test("a newer example wins when earlier responses arrive out of order", async ({
  page,
  request,
}) => {
  let release;
  const gate = new Promise((resolve) => {
    release = resolve;
  });
  let began;
  const started = new Promise((resolve) => {
    began = resolve;
  });
  await page.route("**/api/examples/basic", async (route) => {
    began();
    await gate;
    await route.continue();
  });
  await page.locator("#example").selectOption("basic");
  await page.locator("#load-example").click();
  await started;
  const latest = await request.get("/api/examples/multi-phase", {
    headers: authorization(),
  });
  const expected = (await latest.json()).name;
  await page.locator("#example").selectOption("multi-phase");
  await page.locator("#load-example").click();
  await expect(page.getByLabel("Project name", { exact: true })).toHaveValue(
    expected,
  );
  release();
  await expect(page.locator("#status")).toContainText("Newer edits");
  await expect(page.getByLabel("Project name", { exact: true })).toHaveValue(
    expected,
  );
});

test("editing unapplied JSON invalidates an older pending apply", async ({
  page,
  request,
}) => {
  let release;
  const gate = new Promise((resolve) => {
    release = resolve;
  });
  let began;
  const started = new Promise((resolve) => {
    began = resolve;
  });
  await page.route("**/api/inspect", async (route) => {
    began();
    await gate;
    await route.continue();
  });
  const schedule = JSON.parse(await fixture(request));
  const previousName = schedule.name;
  schedule.name = "First pending apply";
  await page.getByText("Advanced JSON editor", { exact: false }).click();
  await page.locator("#raw-json").fill(JSON.stringify(schedule));
  await page.locator("#apply-json").click();
  await started;
  schedule.name = "KEEP NEWER RAW TEXT";
  const newer = JSON.stringify(schedule);
  await page.locator("#raw-json").fill(newer);
  release();
  await expect(page.locator("#status")).toContainText("Newer edits");
  await expect(page.locator("#raw-json")).toHaveValue(newer);
  await expect(page.getByLabel("Project name", { exact: true })).toHaveValue(
    previousName,
  );
  await expect(page.locator("#export-reviewed")).toBeDisabled();
});

test("a newer file import wins when earlier inspections arrive out of order", async ({
  page,
  request,
}) => {
  const schedule = JSON.parse(await fixture(request));
  let release;
  const gate = new Promise((resolve) => {
    release = resolve;
  });
  const started = page.waitForRequest(
    (request) =>
      request.url().endsWith("/api/inspect") &&
      request.postData()?.includes("OLDER IMPORT"),
  );
  await page.route("**/api/inspect", async (route) => {
    if (route.request().postData()?.includes("OLDER IMPORT")) await gate;
    await route.continue();
  });
  try {
    await page.locator("#import").setInputFiles({
      name: "older.json",
      mimeType: "application/json",
      buffer: Buffer.from(
        JSON.stringify({ ...schedule, name: "OLDER IMPORT" }),
      ),
    });
    await started;
    await page.locator("#import").setInputFiles({
      name: "newer.json",
      mimeType: "application/json",
      buffer: Buffer.from(
        JSON.stringify({ ...schedule, name: "NEWER IMPORT" }),
      ),
    });
    await expect(page.locator("#status")).toContainText("Imported draft");
    release();
    await expect(page.locator("#status")).toContainText("Newer edits");
    await expect(page.getByLabel("Project name", { exact: true })).toHaveValue(
      "NEWER IMPORT",
    );
    expect((await exportedDraft(page)).name).toBe("NEWER IMPORT");
  } finally {
    release();
    await page.unroute("**/api/inspect");
  }
});

test("standalone review runs its hash-allowed branding script", async ({
  page,
  request,
  context,
}) => {
  const response = await request.post("/api/review", {
    headers: authorization(),
    data: await fixture(request),
  });
  expect(response.ok()).toBe(true);
  const html = (await response.json()).html;
  const standalone = await context.newPage();
  try {
    await standalone.route("**/standalone-review", (route) =>
      route.fulfill({ status: 200, contentType: "text/html", body: html }),
    );
    await standalone.goto(new URL("/standalone-review", page.url()).href);
    const previous = await standalone.locator("#jc-quote").textContent();
    await standalone.locator("#jc-hype").click();
    await expect(standalone.locator("#jc-quote")).not.toHaveText(previous);
    await expect(standalone.locator("#jc-voice")).toHaveAttribute(
      "aria-pressed",
      "false",
    );
    await standalone.locator("#jc-roast").click();
    await expect(standalone.locator("#jc-quote")).toContainText("Dilt");
    await standalone.locator("#jc-auto").click();
    await expect(standalone.locator("#jc-auto")).toHaveAttribute(
      "aria-pressed",
      "false",
    );
  } finally {
    await standalone.close();
  }
});
