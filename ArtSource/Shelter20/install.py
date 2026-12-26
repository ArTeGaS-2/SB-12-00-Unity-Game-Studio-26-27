from pathlib import Path
import re,uuid,shutil,json
root=Path(__file__).resolve().parent
assets=root.parents[1]/'Assets'
target=assets/'Resources'/'Shelter20'
target.parent.mkdir(exist_ok=True)
assert not target.exists()
stage=root/'Shelter20'
stage.mkdir()
def guid(s):return uuid.uuid5(uuid.NAMESPACE_URL,'ValeShelter20/'+s).hex
def write(s,txt):(stage/s).write_text(txt,encoding='utf8')
def meta(s,txt):write(s+'.meta','fileFormatVersion: 2\nguid: '+guid(s)+'\n'+txt+'\n')
shutil.copy(root/'Vale.png',stage)
meta('Vale.png','''TextureImporter:
  serializedVersion: 13
  mipmaps:
    enableMipMap: 1
    sRGBTexture: 1
  maxTextureSize: 2048
  textureType: 0
  textureShape: 1
  alphaIsTransparency: 0
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 2
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 1''')
mat=(assets/'materials/New Material.mat').read_text().replace('m_Name: New Material','m_Name: Vale').replace('_Smoothness: 0.5','_Smoothness: 0.28')
mat=re.sub(r'(_BaseColor|_Color): \{.*','\\1: {r: 1, g: 1, b: 1, a: 1}',mat)
mat=re.sub(r'(_(?:BaseMap|MainTex):\s+m_Texture: ).*',r'\1{fileID: 2800000, guid: '+guid('Vale.png')+', type: 3}',mat)
write('Vale.mat',mat)
meta('Vale.mat','''NativeFormatImporter:
  externalObjects: {}
  mainObjectFileID: 2100000''')
template=(assets/'ITEMSV4.fbx.meta').read_text().split('ModelImporter:')[1]
template=template.replace('importAnimation: 1','importAnimation: 0').replace('animationType: 2','animationType: 0').replace('externalObjects: {}','''externalObjects:
  - first:
      type: UnityEngine:Material
      assembly: UnityEngine.CoreModule
      name: Vale
    second: {fileID: 2100000, guid: '''+guid('Vale.mat')+', type: 2}')
for name in json.loads((root/'sizes.json').read_text()):
 f=name+'.fbx'
 shutil.copy(root/f,stage)
 meta(f,'ModelImporter:'+template)
stage.rename(target)
