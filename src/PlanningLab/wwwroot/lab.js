(() => {
  const $ = (id) => document.getElementById(id);
  const limit = 1048576;
  let token = "",
    draft = null,
    revision = 0,
    accepted = -1,
    report = null,
    rawDirty = false;
  let refreshTimer,
    refreshBusy = false,
    refreshAgain = false;
  let replacementId = 0;
  let connecting = false;
  let connected = false;
  const el = (tag, text, attributes = {}) => {
    const node = document.createElement(tag);
    if (text !== undefined) node.textContent = text;
    for (const [key, value] of Object.entries(attributes))
      node.setAttribute(key, value);
    return node;
  };
  const say = (text) => {
    $("status").textContent = text;
  };
  const numericInput = (value) => (value.trim() === "" ? null : Number(value));
  async function api(path, { method = "GET", json } = {}) {
    const response = await fetch(`/api/${path}`, {
      method,
      headers: {
        Authorization: `Bearer ${token}`,
        ...(json !== undefined ? { "Content-Type": "application/json" } : {}),
      },
      body: json,
    });
    const body = await response.json().catch(() => null);
    if (!response.ok) {
      const details = body?.validation?.errors
        ?.map((e) => `${e.path || "/"} [${e.code}]: ${e.message}`)
        .join("; ");
      const error = new Error(
        details ||
          body?.error ||
          `Local lab request failed (${response.status}).`,
      );
      error.body = body;
      throw error;
    }
    return body;
  }
  function guarded(action) {
    return async (event) => {
      try {
        await action(event);
      } catch (error) {
        say(error.message);
      }
    };
  }
  function exportFile(name, content, type) {
    const url = URL.createObjectURL(new Blob([content], { type }));
    const link = el("a", undefined, { href: url, download: name });
    document.body.append(link);
    link.click();
    link.remove();
    setTimeout(() => URL.revokeObjectURL(url), 1000);
  }
  function invalidate() {
    revision++;
    accepted = -1;
    report = null;
    $("export-reviewed").disabled = true;
    $("export-html").disabled = true;
    $("submit-job").disabled = true;
    $("review-output").hidden = true;
    $("checklist").replaceChildren();
    $("errors").replaceChildren();
    $("diagram").replaceChildren();
    $("links").replaceChildren();
    $("revision-status").textContent =
      "Draft changed. Validate again; prior review confirmations were cleared.";
    $("graph-message").textContent =
      "Review is stale. Validate this revision to redraw.";
  }
  function changed() {
    invalidate();
    rawDirty = false;
    $("raw-json").value = JSON.stringify(draft, null, 2);
  }
  function importDraft(value) {
    if (!value || typeof value !== "object" || Array.isArray(value))
      throw new Error("Import a schedule JSON object.");
    // Form editing needs these collections; full contract validation remains server-owned.
    for (const key of [
      "tasks",
      "dependencies",
      "resources",
      "assignments",
      "calendars",
      "assumptions",
    ])
      if (!Array.isArray(value[key]))
        throw new Error(
          `Import requires an array at /${key}. Your previous draft was kept.`,
        );
    for (const key of [
      "tasks",
      "dependencies",
      "resources",
      "assignments",
      "calendars",
    ])
      if (
        value[key].some(
          (row) => !row || typeof row !== "object" || Array.isArray(row),
        )
      )
        throw new Error(
          `/${key} must contain objects. Your previous draft was kept.`,
        );
    if (
      !value.currency ||
      typeof value.currency !== "object" ||
      Array.isArray(value.currency)
    )
      throw new Error(
        "Import requires a currency object. Your previous draft was kept.",
      );
    draft = value;
    changed();
    renderEditor();
  }
  function beginReplacement() {
    return { id: ++replacementId, revision, raw: $("raw-json").value };
  }
  function mayReplace(ticket) {
    if (
      ticket.id === replacementId &&
      ticket.revision === revision &&
      ticket.raw === $("raw-json").value
    )
      return true;
    say(
      "Newer edits or another replacement were kept. Retry loading if you still want to replace this draft.",
    );
    return false;
  }
  async function inspectAndImport(text, ticket) {
    if (new TextEncoder().encode(text).length > limit)
      throw new Error("Import exceeds 1 MiB. Previous draft was kept.");
    await api("inspect", { method: "POST", json: text });
    if (!mayReplace(ticket)) return false;
    importDraft(JSON.parse(text));
    return true;
  }
  function inputFor(label, value, update, choices, type = "text") {
    const input = choices
      ? el("select", undefined, { "aria-label": label })
      : el("input", undefined, { "aria-label": label, type });
    if (choices)
      for (const choice of [
        ...new Set([...choices, value].filter((v) => v !== undefined)),
      ])
        input.append(el("option", choice, { value: choice ?? "" }));
    if (type === "checkbox") input.checked = !!value;
    else input.value = value ?? "";
    // Track typing before blur so pending replacements cannot erase focused edits.
    const editEvent = choices || type === "checkbox" ? "change" : "input";
    input.addEventListener(editEvent, () => {
      update(type === "checkbox" ? input.checked : input.value);
      changed();
    });
    return input;
  }
  function field(title, value, update, type = "text") {
    const label = el("label", title);
    label.append(inputFor(title, value, update, undefined, type));
    return label;
  }
  function id(prefix, rows) {
    let i = 1;
    while (rows.some((row) => row.id === prefix + i)) i++;
    return prefix + i;
  }
  const taskKinds = ["summary", "task", "milestone"],
    resourceKinds = ["work", "material"];
  function taskKind(row, kind) {
    row.kind = kind;
    if (kind === "task") {
      row.duration ??= { value: "1", unit: "days" };
      row.taskType ??= "fixedUnits";
      row.effortDriven ??= false;
    } else {
      delete row.duration;
      delete row.taskType;
      delete row.effortDriven;
    }
    renderEditor();
  }
  function resourceKind(row, kind) {
    row.kind = kind;
    if (kind === "work") {
      row.calendarId ??= draft.calendarId;
      row.hourlyRate ??= "0";
      delete row.unitLabel;
      delete row.unitRate;
    } else {
      row.unitLabel ??= "item";
      row.unitRate ??= "0";
      delete row.calendarId;
      delete row.hourlyRate;
    }
    renderEditor();
  }
  function assignmentKind(row, kind) {
    row.kind = kind;
    if (kind === "work") {
      row.workHours ??= "1";
      row.units ??= "1";
      delete row.quantity;
    } else {
      row.quantity ??= "1";
      delete row.workHours;
      delete row.units;
    }
    renderEditor();
  }
  function table(title, key, columns, makeRow) {
    const container = el("div"),
      wrapper = el("div", undefined, { class: "table" });
    const heading = el("h3", title);
    container.append(heading);
    const tableNode = el("table"),
      head = el("tr");
    for (const col of columns)
      head.append(el("th", col.title, { scope: "col" }));
    head.append(el("th", "Remove", { scope: "col" }));
    const thead = el("thead");
    thead.append(head);
    tableNode.append(thead);
    const body = el("tbody");
    if (draft[key].length > 200)
      container.append(
        el(
          "p",
          `Showing the first 200 of ${draft[key].length} rows. Use the advanced JSON editor for the full collection; exports retain all rows.`,
        ),
      );
    draft[key].slice(0, 200).forEach((row, index) => {
      const tr = el("tr");
      for (const col of columns) {
        const td = el("td"),
          value = col.get ? col.get(row) : row[col.key];
        if (col.visible && !col.visible(row)) td.textContent = "—";
        else
          td.append(
            inputFor(
              `${title} row ${index + 1}: ${col.title}`,
              value,
              (value) => {
                if (col.set) col.set(row, value);
                else row[col.key] = value;
              },
              col.choices,
              col.type,
            ),
          );
        tr.append(td);
      }
      const remove = el("button", "Delete", {
        type: "button",
        "aria-label": `Delete ${title} row ${index + 1}`,
      });
      remove.addEventListener("click", () => {
        draft[key].splice(index, 1);
        changed();
        renderEditor();
      });
      const td = el("td");
      td.append(remove);
      tr.append(td);
      body.append(tr);
    });
    tableNode.append(body);
    wrapper.append(tableNode);
    container.append(wrapper);
    const add = el("button", `Add ${title.toLowerCase().replace(/s$/, "")}`, {
      type: "button",
    });
    add.addEventListener("click", () => {
      draft[key].push(makeRow());
      changed();
      renderEditor();
    });
    container.append(add);
    $("tables").append(container);
  }
  function renderEditor() {
    $("project-fields").replaceChildren(
      field("Project name", draft.name, (v) => {
        draft.name = v;
      }),
      field(
        "Requested start",
        draft.startDate,
        (v) => {
          draft.startDate = v;
        },
        "date",
      ),
      field("Project calendar ID", draft.calendarId, (v) => {
        draft.calendarId = v;
      }),
      field("Currency code", draft.currency.code, (v) => {
        draft.currency.code = v;
      }),
      field(
        "Currency decimal places",
        draft.currency.decimalPlaces,
        (v) => {
          draft.currency.decimalPlaces = numericInput(v);
        },
        "number",
      ),
    );
    $("tables").replaceChildren();
    table(
      "Tasks",
      "tasks",
      [
        { title: "ID", key: "id" },
        { title: "Name", key: "name" },
        { title: "Kind", key: "kind", choices: taskKinds, set: taskKind },
        {
          title: "Parent ID (blank = root)",
          get: (r) => r.parentId,
          set: (r, v) => {
            r.parentId = v || null;
          },
        },
        { title: "Calendar ID", key: "calendarId" },
        {
          title: "WBS",
          key: "wbsCode",
          set: (r, v) => {
            if (v) r.wbsCode = v;
            else delete r.wbsCode;
          },
        },
        {
          title: "Duration",
          get: (r) => r.duration?.value,
          visible: (r) => r.kind === "task",
          set: (r, v) => {
            r.duration = { ...(r.duration || {}), value: v };
          },
        },
        {
          title: "Unit",
          get: (r) => r.duration?.unit,
          choices: ["minutes", "hours", "days", "weeks"],
          visible: (r) => r.kind === "task",
          set: (r, v) => {
            r.duration = { ...(r.duration || {}), unit: v };
          },
        },
        {
          title: "Task type",
          key: "taskType",
          choices: ["fixedUnits", "fixedDuration", "fixedWork"],
          visible: (r) => r.kind === "task",
        },
        {
          title: "Effort driven",
          key: "effortDriven",
          type: "checkbox",
          visible: (r) => r.kind === "task",
        },
      ],
      () => ({
        id: id("task", draft.tasks),
        name: "New task",
        kind: "task",
        parentId: null,
        calendarId: draft.calendarId,
        duration: { value: "1", unit: "days" },
        taskType: "fixedUnits",
        effortDriven: false,
      }),
    );
    table(
      "Dependencies",
      "dependencies",
      [
        { title: "From ID", key: "from" },
        { title: "To ID", key: "to" },
        { title: "Type", key: "type", choices: ["FS", "SS", "FF", "SF"] },
        {
          title: "Lag minutes",
          key: "lagMinutes",
          type: "number",
          set: (r, v) => {
            r.lagMinutes = numericInput(v);
          },
        },
      ],
      () => ({
        from: draft.tasks.find((t) => t.kind !== "summary")?.id || "",
        to: "",
        type: "FS",
        lagMinutes: 0,
      }),
    );
    table(
      "Resources",
      "resources",
      [
        { title: "ID", key: "id" },
        { title: "Name", key: "name" },
        {
          title: "Kind",
          key: "kind",
          choices: resourceKinds,
          set: resourceKind,
        },
        {
          title: "Calendar ID",
          key: "calendarId",
          visible: (r) => r.kind === "work",
        },
        {
          title: "Hourly rate",
          key: "hourlyRate",
          visible: (r) => r.kind === "work",
        },
        {
          title: "Unit label",
          key: "unitLabel",
          visible: (r) => r.kind === "material",
        },
        {
          title: "Unit rate",
          key: "unitRate",
          visible: (r) => r.kind === "material",
        },
      ],
      () => ({
        id: id("resource", draft.resources),
        name: "New resource",
        kind: "work",
        calendarId: draft.calendarId,
        hourlyRate: "0",
      }),
    );
    table(
      "Assignments",
      "assignments",
      [
        { title: "Task ID", key: "taskId" },
        { title: "Resource ID", key: "resourceId" },
        {
          title: "Kind",
          key: "kind",
          choices: resourceKinds,
          set: assignmentKind,
        },
        {
          title: "Work hours",
          key: "workHours",
          visible: (r) => r.kind === "work",
        },
        {
          title: "Allocation (0–1)",
          key: "units",
          visible: (r) => r.kind === "work",
        },
        {
          title: "Quantity",
          key: "quantity",
          visible: (r) => r.kind === "material",
        },
      ],
      () => ({
        taskId: draft.tasks.find((t) => t.kind === "task")?.id || "",
        resourceId: draft.resources.find((r) => r.kind === "work")?.id || "",
        kind: "work",
        workHours: "1",
        units: "1",
      }),
    );
  }
  function ensureApplied() {
    if (rawDirty)
      throw new Error(
        "Apply the advanced JSON text before reviewing, exporting or queueing it.",
      );
    if (!draft) throw new Error("Load or import a draft first.");
  }
  function ensureAccepted() {
    ensureApplied();
    if (accepted !== revision)
      throw new Error("Validate the current revision first.");
  }
  async function review() {
    ensureApplied();
    const version = revision,
      json = JSON.stringify(draft);
    say("Validating this draft…");
    try {
      const result = await api("review", { method: "POST", json });
      if (version !== revision || rawDirty) return;
      accepted = version;
      report = result;
      $("errors").replaceChildren();
      $("review-output").hidden = false;
      const estimate = result.review.estimate;
      $("costs").textContent =
        `Input estimates — Labor: ${estimate.laborDisplay} · Materials: ${estimate.materialsDisplay} · Total: ${estimate.totalDisplay}`;
      $("checklist").replaceChildren();
      for (const item of result.review.items) {
        const label = el("label"),
          checkbox = el("input", undefined, { type: "checkbox" });
        label.append(
          checkbox,
          document.createTextNode(
            item.message + (item.path ? ` (${item.path})` : ""),
          ),
        );
        $("checklist").append(label);
      }
      $("assumptions").replaceChildren(
        ...result.validation.assumptions.map((text) => el("li", text)),
      );
      drawDiagram();
      $("revision-status").textContent =
        `Revision ${revision} validated. Confirm the checklist; native Project acceptance remains pending.`;
      for (const id of ["export-reviewed", "export-html", "submit-job"])
        $(id).disabled = false;
      say("Validation passed. JC approves of checking your work.");
    } catch (error) {
      if (version !== revision || rawDirty) return;
      accepted = -1;
      report = null;
      $("review-output").hidden = true;
      $("diagram").replaceChildren();
      $("links").replaceChildren();
      for (const id of ["export-reviewed", "export-html", "submit-job"])
        $(id).disabled = true;
      $("errors").replaceChildren(
        ...(error.body?.validation?.errors || []).map((e) =>
          el("li", `${e.path || "/"}: ${e.message} [${e.code}]`),
        ),
      );
      $("revision-status").textContent =
        "Validation failed. Fix the field paths above and review again.";
      say(error.message);
    }
  }
  function drawDiagram() {
    const all = draft.tasks.filter((t) => t.kind !== "summary");
    const tasks = all.slice(0, 100),
      ids = new Set(tasks.map((t) => t.id));
    const links = draft.dependencies.filter(
      (d) => ids.has(d.from) && ids.has(d.to),
    );
    const incoming = new Map(tasks.map((t) => [t.id, 0])),
      layers = new Map(tasks.map((t) => [t.id, 0]));
    const outgoing = new Map(tasks.map((t) => [t.id, []]));
    for (const link of links) {
      incoming.set(link.to, incoming.get(link.to) + 1);
      outgoing.get(link.from).push(link);
    }
    const ready = tasks
      .filter((t) => incoming.get(t.id) === 0)
      .map((t) => t.id);
    for (let i = 0; i < ready.length; i++)
      for (const link of outgoing.get(ready[i])) {
        layers.set(
          link.to,
          Math.max(layers.get(link.to), layers.get(link.from) + 1),
        );
        incoming.set(link.to, incoming.get(link.to) - 1);
        if (incoming.get(link.to) === 0) ready.push(link.to);
      }
    const rows = new Map(),
      position = new Map();
    for (const task of tasks) {
      const layer = layers.get(task.id),
        row = rows.get(layer) || 0;
      rows.set(layer, row + 1);
      position.set(task.id, { x: 20 + layer * 300, y: 35 + row * 115 });
    }
    const svg = (tag, attrs = {}, text) => {
      const node = document.createElementNS("http://www.w3.org/2000/svg", tag);
      for (const [k, v] of Object.entries(attrs)) node.setAttribute(k, v);
      if (text !== undefined) node.textContent = text;
      return node;
    };
    const width = tasks.length
      ? Math.max(...[...position.values()].map((p) => p.x)) + 260
      : 400;
    const height = tasks.length
      ? Math.max(...[...position.values()].map((p) => p.y)) + 90
      : 120;
    const graph = svg("svg", {
      width,
      height,
      role: "img",
      "aria-label": `Dependency topology for ${tasks.length} tasks. Text alternative follows.`,
    });
    const defs = svg("defs"),
      marker = svg("marker", {
        id: "arrow",
        viewBox: "0 0 10 10",
        refX: 9,
        refY: 5,
        markerWidth: 7,
        markerHeight: 7,
        orient: "auto-start-reverse",
      });
    marker.append(svg("path", { d: "M 0 0 L 10 5 L 0 10 z" }));
    defs.append(marker);
    graph.append(defs);
    for (const link of links) {
      const a = position.get(link.from),
        b = position.get(link.to);
      graph.append(
        svg("line", {
          x1: a.x + 240,
          y1: a.y + 30,
          x2: b.x,
          y2: b.y + 30,
          "marker-end": "url(#arrow)",
        }),
      );
      graph.append(
        svg(
          "text",
          { x: (a.x + 240 + b.x) / 2, y: (a.y + b.y) / 2 + 20 },
          `${link.type} ${link.lagMinutes >= 0 ? "+" : ""}${link.lagMinutes}m`,
        ),
      );
    }
    for (const task of tasks) {
      const { x, y } = position.get(task.id),
        group = svg("g");
      group.append(
        svg("title", {}, `${task.id}: ${task.name} (${task.kind})`),
        svg("rect", { x, y, width: 240, height: 65, rx: 8 }),
        svg(
          "text",
          { x: x + 10, y: y + 23 },
          task.id.length > 28 ? `${task.id.slice(0, 27)}…` : task.id,
        ),
        svg(
          "text",
          { x: x + 10, y: y + 46 },
          task.name.length > 28 ? `${task.name.slice(0, 27)}…` : task.name,
        ),
      );
      graph.append(group);
    }
    $("diagram").replaceChildren(graph);
    $("graph-message").textContent =
      all.length > 100
        ? `Showing the first 100 of ${all.length} leaf tasks and their mutual links. The complete dependency list is below.`
        : `Showing all ${tasks.length} leaf tasks. Unlinked tasks remain visible.`;
    $("links").replaceChildren(
      ...draft.dependencies.map((d) =>
        el("li", `${d.from} → ${d.to}: ${d.type}, lag ${d.lagMinutes} minutes`),
      ),
    );
    if (!draft.dependencies.length)
      $("links").append(el("li", "No dependencies supplied."));
  }
  async function refreshJobs() {
    if (!token) return;
    if (refreshBusy) {
      refreshAgain = true;
      return;
    }
    refreshBusy = true;
    clearTimeout(refreshTimer);
    try {
      const jobs = await api("simulations");
      $("jobs").replaceChildren();
      for (const job of jobs) {
        const article = el("article", undefined, { class: "job" });
        article.append(
          el("h3", `SIMULATION · ${job.state} · ${job.scenario}`),
          el("p", `Job ${job.id} · submitted ${job.submittedAt}`),
        );
        if (job.error) article.append(el("p", job.error));
        if (job.result) {
          article.append(el("pre", JSON.stringify(job.result, null, 2)));
          const download = el("button", "Download simulation-only.json", {
            type: "button",
          });
          download.addEventListener("click", () =>
            exportFile(
              "simulation-only.json",
              JSON.stringify({ simulation: true, ...job }, null, 2),
              "application/json",
            ),
          );
          article.append(download);
        }
        if (["queued", "running"].includes(job.state)) {
          const cancel = el("button", "Cancel simulation", { type: "button" });
          cancel.addEventListener(
            "click",
            guarded(async () => {
              await api(`simulations/${job.id}/cancel`, { method: "POST" });
              await refreshJobs();
            }),
          );
          article.append(cancel);
        }
        $("jobs").append(article);
      }
      if (!jobs.length) $("jobs").append(el("p", "No simulations yet."));
      if (
        jobs.some((j) => ["queued", "running"].includes(j.state)) &&
        !document.hidden
      )
        refreshTimer = setTimeout(
          () => refreshJobs().catch((e) => say(e.message)),
          800,
        );
    } finally {
      refreshBusy = false;
      if (refreshAgain) {
        refreshAgain = false;
        clearTimeout(refreshTimer);
        queueMicrotask(() => refreshJobs().catch((e) => say(e.message)));
      }
    }
  }
  $("connect-form").addEventListener(
    "submit",
    guarded(async (event) => {
      event.preventDefault();
      if (connecting || connected) return;
      connecting = true;
      const controls = $("connect-form").querySelectorAll("input, button");
      for (const control of controls) control.disabled = true;
      token = $("access-code").value.trim();
      try {
        const example = await api("examples/labor-materials");
        importDraft(example);
        connected = true;
        $("access-code").value = "";
        $("connection").hidden = true;
        $("workspace").hidden = false;
        await review();
        await refreshJobs();
      } finally {
        connecting = false;
        if (!connected) {
          token = "";
          for (const control of controls) control.disabled = false;
        }
      }
    }),
  );
  $("load-example").addEventListener(
    "click",
    guarded(async () => {
      const ticket = beginReplacement();
      const example = await api(`examples/${$("example").value}`);
      if (!mayReplace(ticket)) return;
      importDraft(example);
      await review();
    }),
  );
  $("import").addEventListener(
    "change",
    guarded(async (event) => {
      const file = event.target.files[0];
      if (!file) return;
      const ticket = beginReplacement();
      try {
        if (file.size > limit)
          throw new Error("Import exceeds 1 MiB. Previous draft was kept.");
        const text = new TextDecoder("utf-8", { fatal: true }).decode(
          await file.arrayBuffer(),
        );
        if (await inspectAndImport(text, ticket))
          say("Imported draft. Validate before accepting it.");
      } finally {
        event.target.value = "";
      }
    }),
  );
  $("raw-json").addEventListener("input", () => {
    if (!rawDirty) {
      rawDirty = true;
      invalidate();
    }
    for (const control of document.querySelectorAll(
      "#project-fields input, #tables input, #tables select, #tables button",
    ))
      control.disabled = true;
    say(
      "Advanced JSON has unapplied changes. Apply it before using the forms or proceeding.",
    );
  });
  $("apply-json").addEventListener(
    "click",
    guarded(async () => {
      const ticket = beginReplacement();
      if (await inspectAndImport(ticket.raw, ticket))
        say("JSON applied. Validate the new revision.");
    }),
  );
  $("export-draft").addEventListener(
    "click",
    guarded(() => {
      ensureApplied();
      exportFile(
        "schedule-draft.json",
        JSON.stringify(draft, null, 2),
        "application/json",
      );
    }),
  );
  $("export-reviewed").addEventListener(
    "click",
    guarded(() => {
      ensureAccepted();
      exportFile(
        "schedule-validated.json",
        JSON.stringify(draft, null, 2),
        "application/json",
      );
    }),
  );
  $("export-html").addEventListener(
    "click",
    guarded(() => {
      ensureAccepted();
      exportFile("schedule-review.html", report.html, "text/html");
    }),
  );
  $("review").addEventListener("click", guarded(review));
  $("submit-job").addEventListener(
    "click",
    guarded(async () => {
      ensureAccepted();
      const version = revision;
      const job = await api(`simulations?scenario=${$("scenario").value}`, {
        method: "POST",
        json: JSON.stringify(draft),
      });
      say(
        `Queued fake-adapter job ${job.id} from revision ${version}. No MPP will be generated.`,
      );
      await refreshJobs();
    }),
  );
  $("refresh-jobs").addEventListener("click", guarded(refreshJobs));
  $("clear-jobs").addEventListener(
    "click",
    guarded(async () => {
      await api("simulations", { method: "DELETE" });
      await refreshJobs();
    }),
  );
  document.addEventListener("visibilitychange", () => {
    clearTimeout(refreshTimer);
    if (!document.hidden) refreshJobs().catch((e) => say(e.message));
  });
  window.addEventListener("pagehide", () => clearTimeout(refreshTimer));
  window.addEventListener("beforeunload", (event) => {
    if (draft) {
      event.preventDefault();
      event.returnValue = "";
    }
  });
  const access = new URLSearchParams(location.hash.slice(1)).get("access");
  if (access) {
    $("access-code").value = access;
    history.replaceState(null, "", location.pathname);
    $("connect-form").requestSubmit();
  }
})();
