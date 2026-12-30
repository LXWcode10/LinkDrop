using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
namespace LinkDrop {
 public static class Qr {
  const int N=33;
  static int Mul(int x,int y){int z=0;for(int i=7;i>=0;i--){z=(z<<1)^((z>>7)*0x11D);z^=((y>>i)&1)*x;}return z;}
  static void Bits(List<int> bits,int x,int n){for(int i=n-1;i>=0;i--)bits.Add((x>>i)&1);}
  static byte[] Encode(string value){byte[] data=Encoding.UTF8.GetBytes(value);if(data.Length>78)throw new ArgumentException("QR 内容过长");var bits=new List<int>();Bits(bits,4,4);Bits(bits,data.Length,8);foreach(byte b in data)Bits(bits,b,8);Bits(bits,0,Math.Min(4,640-bits.Count));while(bits.Count%8!=0)bits.Add(0);var code=new List<byte>();for(int i=0;i<bits.Count;i+=8){int x=0;for(int j=0;j<8;j++)x=x*2+bits[i+j];code.Add((byte)x);}for(int i=0;code.Count<80;i++)code.Add((byte)(i%2==0?236:17));
   int[] divisor=new int[20];divisor[19]=1;int root=1;for(int i=0;i<20;i++){for(int j=0;j<20;j++){divisor[j]=Mul(divisor[j],root);if(j+1<20)divisor[j]^=divisor[j+1];}root=Mul(root,2);}
   int[] rem=new int[20];foreach(byte b in code){int factor=b^rem[0];for(int i=0;i<19;i++)rem[i]=rem[i+1];rem[19]=0;for(int i=0;i<20;i++)rem[i]^=Mul(divisor[i],factor);}foreach(int b in rem)code.Add((byte)b);return code.ToArray();
  }
  class Matrix{
   public bool[,] mod=new bool[N,N],used=new bool[N,N];
   public void Set(int x,int y,bool b){if(x>=0&&y>=0&&x<N&&y<N){mod[x,y]=b;used[x,y]=true;}}
   public void Finder(int x,int y){for(int dy=-4;dy<=4;dy++)for(int dx=-4;dx<=4;dx++){int d=Math.Max(Math.Abs(dx),Math.Abs(dy));Set(x+dx,y+dy,d!=2&&d!=4);}}
   public void Align(int x,int y){for(int dy=-2;dy<=2;dy++)for(int dx=-2;dx<=2;dx++)Set(x+dx,y+dy,Math.Max(Math.Abs(dx),Math.Abs(dy))!=1);}
   public void Format(){int b=0x77C4;for(int i=0;i<=5;i++)Set(8,i,((b>>i)&1)!=0);Set(8,7,((b>>6)&1)!=0);Set(8,8,((b>>7)&1)!=0);Set(7,8,((b>>8)&1)!=0);for(int i=9;i<15;i++)Set(14-i,8,((b>>i)&1)!=0);for(int i=0;i<8;i++)Set(N-1-i,8,((b>>i)&1)!=0);for(int i=8;i<15;i++)Set(8,N-15+i,((b>>i)&1)!=0);Set(8,N-8,true);}
  }
  public static byte[] Render(string value){var m=new Matrix();for(int i=0;i<N;i++){m.Set(6,i,i%2==0);m.Set(i,6,i%2==0);}m.Finder(3,3);m.Finder(N-4,3);m.Finder(3,N-4);m.Align(26,26);m.Format();var words=Encode(value);int pos=0;for(int right=N-1;right>=1;right-=2){if(right==6)right=5;for(int v=0;v<N;v++){int y=((right+1)&2)==0?N-1-v:v;for(int j=0;j<2;j++){int x=right-j;if(m.used[x,y])continue;bool bit=pos<words.Length*8&&((words[pos/8]>>(7-pos%8))&1)!=0;pos++;m.mod[x,y]=bit^((x+y)%2==0);}}}
   using(var bitmap=new Bitmap((N+8)*7,(N+8)*7))using(var g=Graphics.FromImage(bitmap))using(var buff=new MemoryStream()){g.Clear(Color.White);for(int y=0;y<N;y++)for(int x=0;x<N;x++)if(m.mod[x,y])g.FillRectangle(Brushes.Black,(x+4)*7,(y+4)*7,7,7);bitmap.Save(buff,ImageFormat.Png);return buff.ToArray();}
  }
 }
}
