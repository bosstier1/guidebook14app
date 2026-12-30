"""Update the HTML and version resources of the supplied Guide Book 14 3.6 x64 host.
No third party build dependencies. Usage: python3 resources.py ORIGINAL_EXE SITE_FOLDER.
First run compile.sh in this directory to create the launcher stub.
"""
from pathlib import Path
from struct import pack,unpack_from,pack_into
import sys,re
def align(n,a):return (n+a-1)//a*a
def u32(data,o):return unpack_from('<I',data,o)[0]
def u16(data,o):return unpack_from('<H',data,o)[0]
def write(data,o,*v):pack_into('<'+'I'*len(v),data,o,*v)
def pe(d):
 p=u32(d,60)
 assert d[p:p+4]==b'PE\0\0' and u16(d,p+4)==0x8664
 op=p+24; sec=op+u16(d,p+20)
 return p,op,sec
def resources(d):
 p,o,h=pe(d)
 sec=next(q for q in range(h,h+40*u16(d,p+6),40) if d[q:q+5]==b'.rsrc')
 va,pos=u32(d,sec+12),u32(d,sec+20)
 def read(start):
  out={}; table=pos+start
  assert not u16(d,table+12)
  for i in range(u16(d,table+14)):
   k,a=unpack_from('<II',d,table+16+i*8)
   if a&0x80000000:out[k]=read(a&0x7fffffff)
   else:
    off,n,cp,_=unpack_from('<IIII',d,pos+a)
    off+=pos-va;out[k]=(bytes(d[off:off+n]),cp)
  return out
 return read(0)
def serialize(tree,va):
 b=bytearray()
 def space(n):
  start=len(b);b.extend(bytes(n));return start
 def emit(tree):
  start=space(16+8*len(tree));pack_into('<H',b,start+14,len(tree))
  for i,(k,v) in enumerate(sorted(tree.items())):
   if isinstance(v,dict):adr=emit(v)|0x80000000
   else:
    data,cp=v;adr=space(16);write(b,adr,va+len(b),len(data),cp,0)
    b.extend(data);space(-len(b)%8)
   write(b,start+16+8*i,k,adr)
  return start
 emit(tree)
 return b
def put(d,tree,original=False):
 p,o,h=pe(d)
 n=u16(d,p+6)
 r=h+40*(n-(2 if original else 0))
 if original:
  assert d[r:r+5]==b'.rsrc' and d[r+40:r+46]==b'.reloc'
  reloc=d[u32(d,r+60):]
  va,pos=u32(d,r+12),u32(d,r+20)
  write(d,o+8,u32(d,o+8)-u32(d,r+16))
  d=d[:pos]
 else:
  assert r+40<=u32(d,o+60)
  pack_into('<H',d,p+6,n+1)
  va,pos=u32(d,o+56),len(d)
 new=serialize(tree,va)
 raw=align(len(new),512)
 write(d,o+8,u32(d,o+8)+raw)
 write(d,o+112+16,va,len(new))
 pack_into('<8sIIIIIIHHI',d,r,b'.rsrc',len(new),va,raw,pos,0,0,0,0,0x40000040)
 d.extend(new);d.extend(bytes(raw-len(new)))
 final=align(va+len(new),4096)
 if original:
  write(d,r+52,final);write(d,r+60,len(d));write(d,o+112+40,final)
  d.extend(reloc);final+=align(u32(d,r+48),4096)
 write(d,o+56,final);write(d,o+64,0)
 assert resources(d)==tree
 return d
if __name__=='__main__':
 orig=bytearray(Path(sys.argv[1]).read_bytes())
 site=Path(sys.argv[2])
 target=Path(__file__).resolve().parent.parent
 tree=resources(orig)
 html=tree[10][101][1033][0]
 assert b'const maps27=' in html and b'const assetRoot37' not in html
 # Keep native HTML structure, data, and the user profile intact.
 js=(site/'guide.js').read_bytes(); css=(site/'guide.css').read_bytes()
 assert b'const assetRoot37' in js and b'installSky38' in js and b'#sky38' in css
 page=(site/'index.html').read_bytes()
 splash=page.split(b'</head><body>',1)[1].split(b'<link rel="stylesheet"',1)[0]
 assert b'id="boot38"' in splash
 # Keep the original CSP and all embedded data. The web and desktop edition
 # share an identical style sheet and launch animation.
 data=html[html.index(b'</head><body>')+len(b'</head><body>'):html.rindex(b'<script>')]
 head=html[:html.index(b'<style>')]
 head=head[:head.index(b'<link rel="icon"')]+page[page.index(b'<link rel="icon"'):page.index(b'<link rel="preload"')]
 html=head+b'<style>'+css+b'</style></head><body>'+splash+data+b'<script>\n'+js+b'</script>\n</body></html>\n'
 assert html.count(css)==1 and html.count(b'<script>')==2 and js in html
 tree[10][101][1033]=(html,0)
 version=bytearray(tree[16][1][1033][0])
 assert u32(version,40)==0xfeef04bd
 for i in (48,56):write(version,i,0x30008)
 tree[16][1][1033]=(bytes(version).replace('3.6.0'.encode('utf-16le'),'3.8.0'.encode('utf-16le')),0)
 app=put(orig,tree,True)
 assert orig[0x400:0xae00]==app[0x400:0xae00]
 (target/'app/GuideBook14.exe').write_bytes(app)
 del tree[10]
 stub=bytearray((target/'build/stub.exe').read_bytes())
 (target/'GuideBook14.exe').write_bytes(put(stub,tree))
 print('Embedded HTML:',len(html),'bytes')
