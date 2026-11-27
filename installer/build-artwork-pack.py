"""Build the public artwork archive from a local manifest; no credentials included."""
import argparse, hashlib, json, zipfile
from pathlib import Path

parser=argparse.ArgumentParser()
parser.add_argument('library',type=Path)
parser.add_argument('--output',type=Path,default=Path('artifacts/LCDPanelStudio-Artwork-v1.zip'))
args=parser.parse_args()
assets=json.loads((args.library/'manifest.json').read_text(encoding='utf-8'))
fields=('Id','Title','OriginalTitle','File','Thumbnail','Source','Author','Width','Height','Frames','Sha256')
public=[]
args.output.parent.mkdir(parents=True,exist_ok=True)
with zipfile.ZipFile(args.output,'w',zipfile.ZIP_DEFLATED) as archive:
    seen=set()
    for asset in assets:
        entry={key:asset.get(key,'') for key in fields}
        for field in ('File','Thumbnail'):
            name=entry[field]
            if Path(name).name!=name or '/' in name or '\\' in name: raise ValueError('Unsafe asset name')
            data=(args.library/name).read_bytes()
            digest=hashlib.sha256(data).hexdigest()
            if field=='File' and digest!=entry['Sha256']: raise ValueError('Source artwork checksum mismatch')
            if field=='Thumbnail':entry['ThumbnailSha256']=digest
            if name not in seen: archive.writestr(name,data);seen.add(name)
        public.append(entry)
    archive.writestr('manifest.json',json.dumps(public,ensure_ascii=False,indent=2).encode('utf-8'))
    archive.writestr('ATTRIBUTION.txt','Third-party artwork collection for compatible 96 x 20 display panels.\nOriginal public source URLs, author display names, titles and SHA-256 checksums are recorded in manifest.json.\nArtwork remains the property of its respective creators. DigitalRCS claims no ownership of these files or endorsement by their creators.\nThe application code license, if any, does not grant rights to third-party artwork.\n')
print(f'{len(public)} assets; {args.output.stat().st_size:,} bytes; SHA256 {hashlib.sha256(args.output.read_bytes()).hexdigest()}')
