"""Task-local native default-diagnostic compiler qualification, version 1.0.0."""
from pathlib import Path
from concurrent.futures import ThreadPoolExecutor
import datetime
import hashlib
import json
import re
import subprocess

import argparse
_parser = argparse.ArgumentParser()
_parser.add_argument('--project', required=True)
_parser.add_argument('--output', required=True)
_parser.add_argument('--editor', required=True)
_arguments = _parser.parse_args()
ROOT = Path(_arguments.project).resolve()
OUT = Path(_arguments.output).resolve()
EDITOR = Path(_arguments.editor).resolve()
DOTNET = EDITOR / 'Data/DotNetSdk/dotnet.exe'
COMPILER = next((EDITOR / 'Data/DotNetSdk/sdk').glob('*/Roslyn/bincore/csc.dll'))


def digest(path):
    with path.open('rb') as source:
        return hashlib.file_digest(source, 'sha256').hexdigest()


def resolve(value):
    path = Path(value.strip().strip('"'))
    return path.resolve() if path.is_absolute() else (ROOT / path).resolve()


def prepare(native, index):
    folder = OUT / (f'{index:04}-' + native.stem)
    folder.mkdir(parents=True, exist_ok=False)
    assert len(str(folder / (native.stem + '.ref.dll'))) < 260
    inputs = {native.resolve()}
    policies = []
    native_warnings = []
    arguments = []

    def expand(path):
        inputs.add(path.resolve())
        for line in path.read_text(encoding='utf-8-sig').splitlines():
            if line.startswith('@'):
                yield from expand(resolve(line[1:]))
            else:
                yield line

    for line in expand(native):
        lowered = line.lower()
        if lowered.startswith(('-out:', '/out:')):
            arguments.append('-out:"' + str(folder / (native.stem + '.dll')) + '"')
        elif lowered.startswith(('-refout:', '/refout:')):
            arguments.append('-refout:"' + str(folder / (native.stem + '.ref.dll')) + '"')
        elif lowered.startswith(('-ruleset:', '/ruleset:')):
            policy = resolve(line.split(':', 1)[1]); inputs.add(policy)
            policies.append({'kind': 'ruleset', 'nativeArgument': line, 'nativePath': str(policy),
                             'nativeSha256': digest(policy), 'action': 'removed_ruleset_restore_defaults'})
        elif lowered.startswith(('-analyzerconfig:', '/analyzerconfig:')):
            raise RuntimeError('Unreviewed analyzer configuration: ' + line)
        elif lowered.startswith(('-warn:', '/warn:', '-nowarn:', '/nowarn:', '-warnaserror', '/warnaserror')):
            native_warnings.append(line)
        else:
            arguments.append(line)
            if line.strip('"').lower().endswith('.cs') and not line.startswith(('-', '/')):
                inputs.add(resolve(line))
            for prefix in ['-r:', '/r:', '-reference:', '/reference:', '-analyzer:', '/analyzer:', '-additionalfile:', '/additionalfile:']:
                if lowered.startswith(prefix):
                    value = line[len(prefix):]
                    if prefix in ['-r:', '/r:', '-reference:', '/reference:'] and '=' in value:
                        value = value.split('=', 1)[1]
                    inputs.add(resolve(value))
    arguments += ['-warn:4', '-warnaserror+']
    response = folder / 'qualification.rsp'
    response.write_bytes(('\r\n'.join(arguments) + '\r\n').encode('utf-8'))
    return {'assembly': native.stem, 'nativeResponse': str(native), 'copiedResponse': str(response),
            'nativeWarningArguments': native_warnings, 'diagnosticPolicy': policies,
            'inputPaths': sorted(str(path) for path in inputs), 'responseSha256': digest(response)}


def compile_one(record):
    command = [str(DOTNET), 'exec', str(COMPILER), '/noconfig', '/nostdlib+', '@' + record['copiedResponse']]
    result = subprocess.run(command, cwd=ROOT, capture_output=True, timeout=180,
                            creationflags=subprocess.CREATE_NO_WINDOW)
    output = result.stdout + result.stderr
    (Path(record['copiedResponse']).parent / 'compiler.log').write_bytes(output)
    diagnostics = re.findall(rb'\b(?:warning|error)\s+[A-Z]+\d+\b', output)
    return dict(record, exitCode=result.returncode, diagnosticCount=len(diagnostics))


def main():
    assert not OUT.exists(), 'Preserve the prior qualification; select a new task-owned output on rerun.'
    OUT.mkdir()
    responses = sorted(path for path in (ROOT / 'Library/Bee/artifacts').glob('*Dbg.dag/*.rsp')
                       if '.cs"' in path.read_text(encoding='utf-8-sig'))
    assert responses, 'No source-bearing native Csc response files were found.'
    records = [prepare(path, index) for index, path in enumerate(responses)]
    paths = {str(DOTNET), str(COMPILER)} | {path for record in records for path in record['inputPaths']}
    before = {path: digest(Path(path)) for path in sorted(paths)}
    started = datetime.datetime.now(datetime.timezone.utc).isoformat()
    with ThreadPoolExecutor(max_workers=4) as workers:
        results = list(workers.map(compile_one, records))
    unchanged = all(digest(Path(path)) == value for path, value in before.items())
    copies_unchanged = all(digest(Path(record['copiedResponse'])) == record['responseSha256'] for record in records)
    passed = unchanged and copies_unchanged and all(result['exitCode'] == 0 and result['diagnosticCount'] == 0 for result in results)
    report = {'formatVersion': 1, 'diagnosticPolicyVersion': 'native-default-diagnostics-v1',
              'startedUtc': started, 'finishedUtc': datetime.datetime.now(datetime.timezone.utc).isoformat(),
              'project': str(ROOT), 'unityEditor': str(EDITOR / 'Unity.exe'), 'compiler': str(COMPILER),
              'scope': 'Every source-bearing native Csc response, default warning severity and warnings-as-errors in private copies; native inputs untouched.',
              'nativeResponseCount': len(records), 'inputs': before, 'assemblies': results,
              'inputsUnchanged': unchanged, 'diagnosticPolicyCopiesUnchanged': copies_unchanged, 'passed': passed}
    (OUT / 'qualification.json').write_text(json.dumps(report, indent=2), encoding='utf-8')
    print(json.dumps({'passed': passed, 'assemblies': len(records), 'diagnostics': sum(x['diagnosticCount'] for x in results),
                      'failed': [x['assembly'] for x in results if x['exitCode'] or x['diagnosticCount']],
                      'inputsUnchanged': unchanged}), flush=True)
    raise SystemExit(0 if passed else 1)


if __name__ == '__main__':
    main()
