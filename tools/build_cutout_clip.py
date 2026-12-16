"""Generate isolated DefaultPS variants for binary 1x cutout coverage.
Run from repo root. Original resx never modified. One immediate per shader.
"""
import base64, hashlib, struct, sys
from pathlib import Path
import xml.etree.ElementTree as ET
from build_ground_decal_tint import checksum, unpack, words

ROOT=Path(__file__).resolve().parent.parent
CORE=ROOT/'src/Vanta.Core'
SPECS={
 'DefaultPSD':('f2acd5f0263e65ca6451ec451f09ee4c8e213331fbb27e4dd182596779a3a2d7',510,[0x700001d,0x100022,1,0x4001,0,0x10000a,1],'VantaCutoutClipDeferred.cso'),
 'DefaultPSF':('7b09edb90f6133e6898c4dbb9811cafba7a4a55bf84a574029db3f8b026d04de',499,[0x700001d,0x100012,1,0x4001,0,0x10003a,0],'VantaCutoutClipForward.cso'),
}
def build(source,sha,index,expected):
 assert hashlib.sha256(source).hexdigest()==sha
 assert source[:4]==b'DXBC' and checksum(source[20:])==source[4:20]
 v,size,count=unpack(source[20:32]);assert size==len(source) and v==1
 offsets=unpack(source[32:32+count*4])
 out=bytearray(source)
 programs=0
 for off in offsets:
  if source[off:off+4]!=b'SHDR':continue
  programs+=1
  length,=unpack(source[off+4:off+8])
  tokens=unpack(source[off+8:off+8+length])
  assert tokens[index:index+7]==expected and tokens[index+7]&2047==13
  # DecalMode=1 path: discard combined sampled alpha * vertex alpha <= .25.
  # Matches the conservative shadow threshold in intent, not native GTA coverage.
  struct.pack_into('<f',out,off+8+4*(index+4),.25)
 assert programs==1
 out[4:20]=checksum(bytes(out[20:]))
 return bytes(out)
if __name__=='__main__':
 root=ET.parse(CORE/'Vanta.Core.Shaders.CoreShadersResource.resx')
 for name,(sha,index,expected,file) in SPECS.items():
  original=base64.b64decode(root.findtext('./data[@name="'+name+'"]/value'))
  patched=build(original,sha,index,expected)
  path=CORE/'Vanta.Core.Shaders'/file
  path.write_bytes(patched)
  print(name,sha,hashlib.sha256(patched).hexdigest(),file)
