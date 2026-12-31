"""Build the frozen replay in a disposable, offline tree."""
import json
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
import zipfile

PIN = "8c8abb0b5f6a7478911ecddc3d8e94384db5e1ed"
HERE = Path(__file__).resolve().parent


def replay(records):
    root = HERE.parents[1]
    scratch = root / "scratch"
    scratch.mkdir(exist_ok=True)
    with tempfile.TemporaryDirectory(dir=scratch) as tmp:
        work = Path(tmp)
        env = dict(os.environ, DOTNET_CLI_HOME=tmp, DOTNET_CLI_TELEMETRY_OPTOUT="1",
                   DOTNET_SKIP_FIRST_TIME_EXPERIENCE="1", DOTNET_NOLOGO="1",
                   DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE="true",
                   NUGET_PACKAGES=str(work / "packages"), NUGET_HTTP_CACHE_PATH=tmp)

        def run(*args, data=None):
            return subprocess.run(args, cwd=work, env=env, input=data, capture_output=True,
                                  check=True, timeout=900).stdout

        run("git", "-C", root, "archive", "--format=zip", "-o", work / "src.zip", PIN, "dotnet")
        with zipfile.ZipFile(work / "src.zip") as archive:
            archive.extractall(work)
        shutil.copyfile(HERE / "Program.cs", work / "Program.cs")
        (work / "Bridge.csproj").write_text("""<Project Sdk="Microsoft.NET.Sdk">
<PropertyGroup>
  <OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework>
  <ImplicitUsings>enable</ImplicitUsings><EnableDefaultCompileItems>false</EnableDefaultCompileItems>
</PropertyGroup>
<ItemGroup>
  <Compile Include="Program.cs"/>
  <ProjectReference Include="dotnet/src/Replay/Replay.csproj"/>
</ItemGroup>
</Project>""")
        (work / "NuGet.Config").write_text(
            "<configuration><packageSources><clear/></packageSources></configuration>")
        run("dotnet", "restore", "Bridge.csproj", "--configfile", "NuGet.Config", "-p:NuGetAudit=false")
        run("dotnet", "build", "Bridge.csproj", "--no-restore", "--disable-build-servers")
        data = "".join(json.dumps({k: r[k] for k in ("match_id", "format", "events")})
                       + "\n" for r in records)
        rows = run("dotnet", "bin/Debug/net10.0/Bridge.dll", data=data.encode()).splitlines()
        if len(rows) != len(records):
            raise ValueError("bridge_count")
        return [json.loads(row) for row in rows]
