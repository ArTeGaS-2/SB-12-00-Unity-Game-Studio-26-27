from PIL import Image,ImageDraw,ImageFont
from math import *
colors=['182839','344758','738994','c6d9d8','fff2ce','ffbf36','f57924','da3841','932639','17877e','6bbe65','2daee1','91edff','31559e','80402e','c67942','edb97d','6450a2','414d38','849451','fdfdf3','60393b','0e1824','5cdbb1']
im=Image.new('RGB',(2048,1024))
def c(i):return '#'+colors[i]
for i in range(32):
 t=Image.new('RGB',(256,256),c(i if i<24 else [7,9,5,13,0,17,8,6][i-24]))
 d=ImageDraw.Draw(t)
 def txt(y,s,h,k):
  f=ImageFont.truetype('C:/Windows/Fonts/arialbd.ttf',h)
  d.text((128,y),s,font=f,anchor='mm',fill=c(k))
 def oval(x,y,w,h,k):d.ellipse((x-w,y-h,x+w,y+h),c(k))
 def rect(x,y,w,h,k):d.rectangle((x,y,x+w,y+h),c(k))
 if i in (24,25,26):
  txt(33,'•  VALE  •',20,0 if i==26 else 4)
  oval(128,112,91,65,4)
  if i==24:
   for x in [104,150]:oval(x,116,44,44,7)
   d.polygon([(128+int(cos(j*pi/5)*[17,49][j%2]),80+int(sin(j*pi/5)*[11,24][j%2])) for j in range(10)],c(9))
   oval(86,115,7,12,4)
  if i==25:
   for x,y in [(92,96),(151,131),(157,82)]:
    oval(x,y,31,19,8);oval(x+13,y-11,12,6,4);oval(x-15,y+3,6,4,6)
  if i==26:
   for x,y in [(70,66),(103,91)]:
    d.rounded_rectangle((x,y,x+85,y+65),9,c(5),c(14),5)
    for a in range(3):
     for b in range(2):oval(x+20+a*22,y+22+b*20,4,4,14)
  txt(205,['SOUP','BEANS','CRISP'][i-24],48,0 if i==26 else 4)
 if i==27:
  d.polygon([(128,33),(183,122),(177,151),(158,172),(99,172),(74,145),(74,120)],c(12))
  oval(128,133,54,46,12);oval(103,132,8,15,20);txt(209,'RILL',39,20)
 if i==28:
  txt(72,'84%',85,23);rect(29,139,195,78,3);rect(36,146,181,64,0)
  for j in range(5):rect(42+j*29,151,22,53,23)
 if i==29:
  txt(52,'FIELD',42,4);txt(99,'GUIDE',42,4)
  oval(167,160,33,33,5)
  d.polygon([(25,219),(105,131),(145,182),(174,164),(230,219)],c(23))
 if i==30:
  txt(53,'A',57,4)
  for x in (96,160):oval(x,122,38,38,4)
  d.polygon([(59,131),(197,131),(128,216)],c(4))
 if i==31:txt(85,'FUSE',63,0);txt(172,'10 A',54,4)
 im.paste(t,(i%8*256,i//8*256))
im.save('Vale.png')
