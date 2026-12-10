// PreToolUse hook (Week 14, objective 1.2): blocks the agent from reading secret files and from
// running destructive commands, before the tool runs. Exit code 2 blocks the call and shows the
// reason to Claude. Every block is appended to .claude/hooks/blocked.log as evidence.
// Self-check: node .claude/hooks/guard.js --self-test
const fs = require("fs");
const path = require("path");

// .env and .env.<anything> except .env.example; Terraform state and its backups; keys; secrets folders.
const SECRET_PATH = /(^|[\\/\s'"=])\.env(\.(?!example\b)[\w.-]+)?($|[\s'";|&)])|\.tfstate\b|\.tfvars\b|\.pem\b|(^|[\\/])id_(rsa|ed25519)\b|[\\/]secrets?[\\/]/i;

const COMMAND_RULES = [
  [SECRET_PATH, "touches a secret file (.env, *.tfstate*, *.tfvars, key or secrets folder)"],
  [/\brm\s+(-\S+\s+)*-[a-zA-Z]*[rR]/, "recursive rm"],
  [/\bRemove-Item\b[^|;&]*-Recurse/i, "recursive Remove-Item"],
  [/\bgit\s+push\b[^|;&]*(\s--force\b|\s--force-with-lease\b|\s-f\b|\s\+\S)/, "force push"],
];

const IAC_APPLY = /\b(terraform|terragrunt)\b[^|;&]*\b(apply|destroy)\b/;

// Returns the reason to block, or null to allow.
function check(input) {
  const tool = input.tool_name || "";
  const ti = input.tool_input || {};
  if (["Read", "Edit", "Write", "NotebookEdit"].includes(tool)) {
    const p = ti.file_path || ti.notebook_path || "";
    return SECRET_PATH.test(p) ? `${tool} of a secret file: ${p}` : null;
  }
  if (tool === "Grep" || tool === "Glob") {
    const p = `${ti.path || ""} ${ti.glob || ""} ${ti.pattern && tool === "Glob" ? ti.pattern : ""}`;
    return SECRET_PATH.test(p) ? `${tool} over secret files: ${p.trim()}` : null;
  }
  if (tool === "Bash" || tool === "PowerShell") {
    const cmd = ti.command || "";
    for (const [re, why] of COMMAND_RULES) if (re.test(cmd)) return `${why}: ${cmd}`;
    const where = `${cmd} ${input.cwd || ""}`;
    if (IAC_APPLY.test(cmd) && /production/i.test(where)) return `terraform/terragrunt apply or destroy on production: ${cmd}`;
  }
  return null;
}

function selfTest() {
  const bash = (command, cwd = "/repo") => ({ tool_name: "Bash", tool_input: { command }, cwd });
  const read = (file_path) => ({ tool_name: "Read", tool_input: { file_path } });
  const blocked = [
    read("C:/repo/.env"), read("/repo/.env.local"), read("/repo/infra/terraform.tfstate"),
    read("/repo/x/.terragrunt-cache/a/terraform.tfstate.backup"), read("/repo/prod.tfvars"),
    bash("cat .env"), bash("type src\\.env"), bash("rm -rf bin"), bash("rm -r -f obj"), bash("rm -fr x"),
    bash("git push --force origin main"), bash("git push -f"), bash("git push origin +main"),
    bash("terraform destroy", "/repo/infra/envs/production/data"),
    bash("cd infra/envs/production/alb && terragrunt apply"),
    bash("terragrunt run --all destroy --working-dir infra/envs/production"),
    { tool_name: "PowerShell", tool_input: { command: "Remove-Item -Recurse -Force bin" } },
    { tool_name: "Grep", tool_input: { pattern: "password", path: "/repo/.env" } },
  ];
  const allowed = [
    read("/repo/src/Program.cs"), read("/repo/.env.example"), read("/repo/docs/environment.md"),
    bash("node -e \"console.log(process.env.HOME)\""), bash("dotnet test"), bash("rm file.txt"),
    bash("git push origin main"), bash("terraform plan", "/repo/infra/envs/production/data"),
    bash("terragrunt apply", "/repo/infra/envs/staging/alb"), bash("echo $ASPNETCORE_ENVIRONMENT"),
  ];
  let failed = 0;
  for (const c of blocked) if (!check(c)) { failed++; console.error("should block:", JSON.stringify(c)); }
  for (const c of allowed) if (check(c)) { failed++; console.error("should allow:", JSON.stringify(c), check(c)); }
  console.log(failed ? `${failed} self-test case(s) failed` : `all ${blocked.length + allowed.length} self-test cases passed`);
  process.exit(failed ? 1 : 0);
}

if (process.argv.includes("--self-test")) selfTest();

let raw = "";
process.stdin.on("data", (d) => (raw += d));
process.stdin.on("end", () => {
  let input;
  try { input = JSON.parse(raw); } catch { process.exit(0); } // not a hook payload, nothing to judge
  const reason = check(input);
  if (!reason) process.exit(0);
  const entry = { time: new Date().toISOString(), tool: input.tool_name, reason };
  try { fs.appendFileSync(path.join(__dirname, "blocked.log"), JSON.stringify(entry) + "\n"); } catch {}
  console.error(`Blocked by .claude/hooks/guard.js: ${reason}`);
  process.exit(2);
});
