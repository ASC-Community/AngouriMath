"""Packs the kernel and the checked methods, installs both from a folder in new projects outside of the repository, and runs the
examples of their readmes and of Examples.cs there. What is printed has to be what the comments under the examples say.

    python3 Sources/Tests/PackageTest/run.py [PACKAGES]

PACKAGES is a folder for the packages, if they are to be kept. All else is written to a temporary folder. This includes the
packages that NuGet unpacks: its usual folder would keep this preview, and would give it for each later one of the same version.
https://github.com/asc-community/AngouriMath/issues/2766
"""
import os, pathlib, re, shutil, subprocess, sys, tempfile, xml.etree.ElementTree as ET, zipfile

HERE = pathlib.Path(__file__).resolve().parent
SOURCES = HERE.parent.parent
KERNEL, CHECKING, ENGINE = 'AngouriMath.Kernel', 'AngouriMath.Checking', 'AngouriMath'
failed = []

def check(what, ok, detail=''):
    print(('pass  ' if ok else 'FAIL  ') + what + ('' if ok else f'\n{detail}'), flush=True)
    if not ok: failed.append(what)

def dotnet(*arguments, **settings):
    done = subprocess.run(['dotnet', *map(str, arguments)], stdout=subprocess.PIPE, stderr=subprocess.STDOUT, encoding='utf-8', **settings)
    if done.returncode: sys.exit(f'dotnet {arguments[0]} failed:\n{done.stdout}')
    return done.stdout

def read(package, version, packages):
    """The files in a package, and what it depends on."""
    with zipfile.ZipFile(packages / f'{package}.{version}.nupkg') as z:
        names, readme = set(z.namelist()), z.read('PackageReadme.md').decode('utf-8-sig')
        nuspec = ET.fromstring(z.read(f'{package}.nuspec'))
    tag = lambda e: e.tag.split('}')[-1]
    return names, readme, {e.get('id'): e.get('version') for e in nuspec.iter() if tag(e) == 'dependency'}

def program_of(readme):
    """The first example of a readme, as a program with its output in comments. The text block after it is what its last line prints."""
    code, rest = re.search(r'```csharp\n(.*?)```(.*)', readme, re.S).groups()
    last = re.search(r'\A[^`]*?```\n(.*?)```', rest, re.S)
    return code + ''.join(f'// {line}\n' for line in (last[1].splitlines() if last else []))

def expected(program):
    """The comments that are under a line that prints."""
    lines, under = [], False
    for line in program.splitlines():
        if line.lstrip().startswith('Console.WriteLine('): under = True
        elif under and line.startswith('// '): lines.append(line[3:])
        else: under = False
    return lines

def run(name, program, package, version, folder):
    project = folder / name
    project.mkdir()
    (project / 'Program.cs').write_text(program, encoding='utf-8')
    (project / f'{name}.csproj').write_text(f'''<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="{package}" Version="{version}" />
  </ItemGroup>
</Project>
''', encoding='utf-8')
    environment = {**os.environ, 'NUGET_PACKAGES': str(folder / 'unpacked')}
    dotnet('build', project, '-c', 'Release', '-o', project / 'out', cwd=folder, env=environment)
    # Numbers of about 100 digits are cut in the readme.
    printed = re.sub(r'(\.\d{4})\d{60,}', r'\1...', dotnet(project / 'out' / f'{name}.dll', cwd=folder, env=environment)).splitlines()
    wanted = expected(program)
    check(f'{name} prints its {len(wanted)} lines', wanted and printed == wanted, 'printed:\n' + '\n'.join(printed) + '\nexpected:\n' + '\n'.join(wanted))

with tempfile.TemporaryDirectory(prefix='angourimath-packages-') as temporary:
    folder = pathlib.Path(temporary)
    packages = pathlib.Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else folder / 'packages'
    for project in KERNEL, CHECKING:
        dotnet('pack', SOURCES / project, '-c', 'Release', '-o', packages)
    version = dotnet('msbuild', SOURCES / KERNEL, '-getProperty:Version').strip()
    engine = dotnet('msbuild', SOURCES / ENGINE, '-getProperty:Version').strip()
    # The version of the library under development need not be published yet, so it is not taken from nuget.org. A build of all its frameworks also packs it.
    dotnet('build', SOURCES / ENGINE, '-c', 'Release')
    shutil.copy(SOURCES / ENGINE / 'bin' / 'Release' / f'{ENGINE}.{engine}.nupkg', packages)

    programs = {'Examples': (CHECKING, (HERE / 'Examples.cs').read_text(encoding='utf-8'))}
    for package, wanted in (KERNEL, {}), (CHECKING, {KERNEL: version, ENGINE: engine}):
        names, readme, dependencies = read(package, version, packages)
        check(f'{package} depends on {wanted or "nothing"}', dependencies == wanted, dependencies)
        parts = {'icon.png', f'lib/net10.0/{package}.dll', f'lib/net10.0/{package}.xml'}
        check(f'{package} has its icon and its documentation', parts <= names, names)
        check(f'{package} has symbols', (packages / f'{package}.{version}.snupkg').exists())
        programs['ReadmeOf' + package.split('.')[-1]] = package, program_of(readme)

    # Only the three packages come from the folder, and never from nuget.org.
    (folder / 'nuget.config').write_text(f'''<configuration>
  <packageSources>
    <clear />
    <add key="folder" value="{packages}" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" protocolVersion="3" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="folder"><package pattern="AngouriMath" /><package pattern="AngouriMath.*" /></packageSource>
    <packageSource key="nuget.org"><package pattern="*" /></packageSource>
  </packageSourceMapping>
</configuration>
''', encoding='utf-8')
    for name, (package, program) in programs.items(): run(name, program, package, version, folder)

print(f'{len(failed)} failed')
sys.exit(1 if failed else 0)
