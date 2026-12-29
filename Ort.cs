using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using P=System.IntPtr;

// Windows x64 ABI, OrtApi v20. The bundled DLL and the API offsets are versioned together.
sealed class Ort : IDisposable {
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern P LoadLibraryEx(string path,P reserved,uint flags);
    [DllImport("kernel32.dll",CharSet=CharSet.Ansi,ExactSpelling=true)]
    static extern P GetProcAddress(P lib,string name);
    delegate P Base();
    delegate P Api(int version);
    delegate P Message(P status);
    delegate void Release(P value);
    delegate P NewEnv(int level,string name,out P env);
    delegate P Unary(P value);
    delegate P NewOptions(out P options);
    delegate P Option(P options,int value);
    delegate P NewSession(P env,P data,long size,P options,out P session);
    delegate P Memory(int allocator,int type,out P mem);
    delegate P Tensor(P info,P data,long bytes,long[] shape,long rank,int type,out P tensor);
    delegate P RunModel(P session,P options,ref P inputName,ref P value,long count,ref P outputName,long outputCount,out P result);
    delegate P Get(P item,out P value);
    delegate P Count(P info,out long length);
    static P api;
    P env,options,memory,det,rec;
    static T FuncAt<T>(P ptr) where T:class {
        return (T)(object)Marshal.GetDelegateForFunctionPointer(ptr,typeof(T));
    }
    static T Fn<T>(int id) where T:class {return FuncAt<T>(Marshal.ReadIntPtr(api,8*id));}
    static void Free(int id,P ptr){if(ptr!=P.Zero)Fn<Release>(id)(ptr);}
    static void Check(P status){
        if(status==P.Zero)return;
        string error=Marshal.PtrToStringAnsi(Fn<Message>(2)(status));
        Free(93,status);throw new InvalidOperationException(error);
    }
    static byte[] Resource(string name){
        using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
        using(var b=new BinaryReader(s))return b.ReadBytes((int)s.Length);
    }
    public static string[] Dictionary(){
        return ("\n"+System.Text.Encoding.UTF8.GetString(Resource("keys.txt"))+"\n ").Split('\n');
    }
    static bool Valid(string path){
        if(!File.Exists(path))return false;
        using(var h=SHA256.Create())using(var f=File.OpenRead(path))
            return BitConverter.ToString(h.ComputeHash(f)).Replace("-","")=="2F92A249542D4D91302807CD2A873A91D89F712DE87A029E9A7F755E21355952";
    }
    static void Load(){
        if(api!=P.Zero)return;
        string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"QuickShot","ocr-1.20.1-x64");
        Directory.CreateDirectory(dir);
        string file=Path.Combine(dir,"onnxruntime.dll");
        if(!Valid(file)){
            string tmp=Path.Combine(dir,Guid.NewGuid().ToString("N")+".tmp");
            try{
                File.WriteAllBytes(tmp,Resource("onnxruntime.dll"));
                if(!Valid(tmp))throw new InvalidDataException("OCR 组件校验失败");
                if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);
            }finally{if(File.Exists(tmp))File.Delete(tmp);}
        }
        P lib=LoadLibraryEx(file,P.Zero,0x900);
        if(lib==P.Zero)throw new InvalidOperationException("OCR 引擎加载失败（"+Marshal.GetLastWin32Error()+"）。请安装 Microsoft Visual C++ 2015–2022 x64 运行库后重试。");
        P root=FuncAt<Base>(GetProcAddress(lib,"OrtGetApiBase"))();
        api=FuncAt<Api>(Marshal.ReadIntPtr(root))(20);
        if(api==P.Zero)throw new InvalidOperationException("OCR 引擎版本不匹配");
    }
    public Ort(){
        Load();
        try{
            Check(Fn<NewEnv>(3)(3,"QuickShot",out env));
            Check(Fn<Unary>(6)(env));
            Check(Fn<NewOptions>(10)(out options));
            Check(Fn<Option>(24)(options,Math.Min(4,Math.Max(1,Environment.ProcessorCount/2))));
            Check(Fn<Option>(23)(options,99));
            Check(Fn<Memory>(69)(1,0,out memory));
            det=Session("det.onnx");rec=Session("rec.onnx");
        }catch{Dispose();throw;}
    }
    P Session(string name){
        byte[] model=Resource(name);
        var pin=GCHandle.Alloc(model,GCHandleType.Pinned);
        try{P session;Check(Fn<NewSession>(8)(env,pin.AddrOfPinnedObject(),model.Length,options,out session));return session;}
        finally{pin.Free();}
    }
    public float[] Run(bool detect,float[] data,int w,int h){
        var pin=GCHandle.Alloc(data,GCHandleType.Pinned);
        P input=P.Zero,output=P.Zero,info=P.Zero;
        P x=Marshal.StringToHGlobalAnsi("x"),y=Marshal.StringToHGlobalAnsi(detect?"sigmoid_0.tmp_0":"softmax_11.tmp_0");
        try{
            Check(Fn<Tensor>(49)(memory,pin.AddrOfPinnedObject(),4L*data.Length,new long[]{1,3,h,w},4,1,out input));
            Check(Fn<RunModel>(9)(detect?det:rec,P.Zero,ref x,ref input,1,ref y,1,out output));
            Check(Fn<Get>(65)(output,out info));
            long count;Check(Fn<Count>(64)(info,out count));
            if(count<1||count>50000000)throw new InvalidDataException("OCR 输出尺寸异常");
            P result;Check(Fn<Get>(51)(output,out result));
            float[] values=new float[(int)count];Marshal.Copy(result,values,0,values.Length);return values;
        }finally{
            Free(99,info);Free(96,output);Free(96,input);
            Marshal.FreeHGlobal(x);Marshal.FreeHGlobal(y);pin.Free();
        }
    }
    public void Dispose(){Free(95,rec);Free(95,det);Free(94,memory);Free(100,options);Free(92,env);}
}
