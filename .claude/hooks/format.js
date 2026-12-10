// PostToolUse hook (Week 14, objective 1.2): after the agent edits a file, format it and type-check.
// .cs: dotnet format (whitespace + style) on that file, then dotnet build as the type check.
// .tf: terraform fmt on that file. Exit code 2 sends the errors back to Claude to fix.
const { execFileSync } = require("child_process");
const path = require("path");

let raw = "";
process.stdin.on("data", (d) => (raw += d));
process.stdin.on("end", () => {
  let input;
  try { input = JSON.parse(raw); } catch { process.exit(0); }
  const file = (input.tool_input || {}).file_path || "";
  const root = process.env.CLAUDE_PROJECT_DIR || path.resolve(__dirname, "..", "..");
  const run = (cmd, args) => execFileSync(cmd, args, { cwd: root, encoding: "utf8", stdio: "pipe" });
  try {
    if (file.endsWith(".cs")) {
      run("dotnet", ["format", "ContractHub.slnx", "--include", path.relative(root, file)]);
      run("dotnet", ["build", "ContractHub.slnx", "--no-restore", "-v", "q", "-nologo"]);
    } else if (file.endsWith(".tf")) {
      run("terraform", ["fmt", file]);
    }
    process.exit(0);
  } catch (e) {
    const out = `${e.stdout || ""}${e.stderr || ""}`.split("\n").filter((l) => /error|warn/i.test(l)).slice(0, 20).join("\n");
    console.error(`format.js: check failed after editing ${file}\n${out || e.message}`);
    process.exit(2);
  }
});
