import { spawn, spawnSync } from "node:child_process";
import { randomUUID } from "node:crypto";
import path from "node:path";
import { fileURLToPath } from "node:url";

const port = process.argv[2];
if (!/^\d+$/.test(port || "") || Number(port) < 1 || Number(port) > 65535) {
  throw new Error("A valid isolated test port is required.");
}
if (!process.env.PLANNING_LAB_TOKEN) {
  throw new Error("A per-run local test token is required.");
}
const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "..");
const hasDotnet = !spawnSync("dotnet", ["--version"], { stdio: "ignore" })
  .error;
const name = `diltz-browser-test-${process.pid}-${randomUUID().slice(0, 8)}`;
const image =
  "mcr.microsoft.com/dotnet/sdk:10.0@sha256:aff8e56307cc2389d1b07d60a2d9512402361d445be6e24630e1edf89ae50bcd";
const command = hasDotnet ? "dotnet" : "docker";
const args = hasDotnet
  ? [
      "run",
      "--project",
      "src/PlanningLab/PlanningLab.csproj",
      "-c",
      "Release",
      "--no-launch-profile",
    ]
  : [
      "run",
      "--rm",
      "--name",
      name,
      "--mount",
      `type=bind,src=${root},dst=/source,readonly`,
      "--tmpfs",
      "/work:rw,exec",
      "-e",
      "PLANNING_LAB_TOKEN",
      "-e",
      "DOTNET_CLI_HOME=/work/home",
      "-e",
      "ASPNETCORE_URLS=http://0.0.0.0:8080",
      "-p",
      `${port}:8080`,
      image,
      "sh",
      "-ec",
      `mkdir -p /work/src
cp -R /source/contracts /source/fixtures /work/
cp -R /source/src/PlanningLab /source/src/ScheduleValidation /work/src/
dotnet restore /work/src/PlanningLab/PlanningLab.csproj --locked-mode --nologo
dotnet run --project /work/src/PlanningLab/PlanningLab.csproj -c Release --no-restore --no-launch-profile`,
    ];
const child = spawn(command, args, {
  cwd: root,
  stdio: "inherit",
  env: {
    ...process.env,
    ASPNETCORE_URLS: `http://0.0.0.0:${port}`,
  },
});
let stopping = false;
function stop() {
  if (stopping) return;
  stopping = true;
  if (!hasDotnet) {
    spawnSync("docker", ["stop", "--time", "5", name], { stdio: "ignore" });
  }
  child.kill("SIGTERM");
}
process.on("SIGINT", stop);
process.on("SIGTERM", stop);
child.on("error", () => {
  console.error("Could not start the owned browser-test server.");
  process.exitCode = 1;
});
child.on("exit", (code) => {
  process.exitCode = stopping ? 0 : (code ?? 1);
});
