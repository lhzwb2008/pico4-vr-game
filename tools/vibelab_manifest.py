#!/usr/bin/env python3
"""Write .vibelab-prebuilt.json for a Unity Android Gradle export (PICO Vibe Lab cloud packager).

Schema from https://developer-cn.picoxr.com/document/distribute/pico-vibelab-requirements/ (appendix A).
Usage: python3 tools/vibelab_manifest.py <export-dir> [--unity 6000.0.85f2]
Run it in the exported project root (next to settings.gradle) after IL2CPP has been prebuilt.
"""
import argparse, datetime, hashlib, json, os, re, sys


def sha256(path):
    h = hashlib.sha256()
    with open(path, 'rb') as f:
        for chunk in iter(lambda: f.read(1 << 20), b''):
            h.update(chunk)
    return h.hexdigest()


def prop(props, key):
    m = re.search(r'^' + re.escape(key) + r'=(.*)$', props, re.M)
    return m.group(1).strip() if m else None


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('root')
    ap.add_argument('--unity', help='Unity editor version, e.g. 6000.0.85f2 (default: parsed from gradle.properties)')
    a = ap.parse_args()
    root = os.path.abspath(a.root)
    props = open(os.path.join(root, 'gradle.properties')).read()
    jni = os.path.join(root, 'unityLibrary/src/main/jniLibs/arm64-v8a')
    meta = os.path.join(root, 'unityLibrary/src/main/assets/bin/Data/Managed/Metadata/global-metadata.dat')
    il2cpp = os.path.join(jni, 'libil2cpp.so')
    for p in (il2cpp, meta):
        if not os.path.isfile(p):
            sys.exit('missing ' + p)
    if os.path.isdir(os.path.join(root, 'unityLibrary/src/main/Il2CppOutputProject')):
        sys.exit('Il2CppOutputProject still present: delete it and disable buildIl2Cpp first')
    unity = a.unity
    if not unity:
        m = re.search(r'editors/([0-9a-z.]+)/Editor', props)
        unity = m.group(1) if m else sys.exit('pass --unity')
    sos = sorted(f for f in os.listdir(jni) if f.endswith('.so'))  # byte order == LC_ALL=C
    doc = {
        'schema': 1,
        'processor_revision': 'il2cpp-prebuild-v6',
        'il2cpp_so_sha256': sha256(il2cpp),
        'global_metadata_sha256': sha256(meta),
        'unity_version': unity,
        'unity_template_version': str(prop(props, 'unityTemplateVersion')),
        'ndk_version': prop(props, 'unity.androidNdkVersion'),
        'abi': ['arm64-v8a'],
        'target_sdk': int(prop(props, 'unity.targetSdkVersion')),
        'native_inventory': [{'name': f, 'sha256': sha256(os.path.join(jni, f))} for f in sos],
        'generated_at': datetime.datetime.now(datetime.timezone.utc).strftime('%Y-%m-%dT%H:%M:%SZ'),
    }
    out = os.path.join(root, '.vibelab-prebuilt.json')
    tmp = out + '.tmp'
    with open(tmp, 'w') as f:
        json.dump(doc, f, indent=2)
        f.write('\n')
    os.replace(tmp, out)
    print('wrote', out)


if __name__ == '__main__':
    main()
