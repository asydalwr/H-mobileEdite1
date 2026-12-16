package com.asydalwr.hmobileedite.companion;

import android.app.*;
import android.content.*;
import android.net.Uri;
import android.os.Bundle;
import android.security.keystore.*;
import android.widget.*;
import android.view.View;
import java.net.*;
import java.io.*;
import java.security.*;
import java.security.cert.X509Certificate;
import java.security.cert.CertificateException;
import java.util.*;
import java.util.concurrent.*;
import javax.net.ssl.*;
import org.json.*;
import static java.nio.charset.StandardCharsets.UTF_8;

public class Main extends Activity {
    static final int PORT=29117, BLOCK=262144;
    LinearLayout panel;
    EditText payload,code;
    TextView status;
    Button send,receive;
    volatile boolean busy;
    volatile Closeable active;
    String t(String ar,String en){return Locale.getDefault().getLanguage().equals("en")?en:ar;}
    TextView label(String s){
        TextView v=new TextView(this);v.setText(s);v.setTextSize(17);v.setTextIsSelectable(true);v.setPadding(0,16,0,16);panel.addView(v);return v;
    }
    Button button(String s,View.OnClickListener action){
        Button b=new Button(this);b.setText(s);b.setOnClickListener(action);panel.addView(b);return b;
    }
    public void onCreate(Bundle state){
        super.onCreate(state);
        ScrollView scroll=new ScrollView(this);
        panel=new LinearLayout(this);panel.setOrientation(LinearLayout.VERTICAL);panel.setPadding(45,80,45,50);
        scroll.addView(panel);setContentView(scroll);
        label("H-mobileEdite   •   1.0.0").setTextSize(26);
        label(t("على شبكة موثوقة، اختر ملفاً أو أدخل بيانات الاقتران من هاتف المرسل مباشرة.","On a trusted LAN, choose a file or enter pairing details directly from the sender."));
        send=button(t("اختيار ملف للإرسال","Choose file to send"),v->startActivityForResult(new Intent(Intent.ACTION_OPEN_DOCUMENT).setType("*/*").addCategory(Intent.CATEGORY_OPENABLE),1));
        payload=new EditText(this);payload.setHint("HM1:…");panel.addView(payload);
        code=new EditText(this);code.setHint(t("الرمز","Code"));code.setInputType(2);panel.addView(code);
        receive=button(t("استقبال","Receive"),v->{
            String pair=payload.getText().toString().trim(),pin=code.getText().toString();
            work(()->download(pair,pin));
        });
        button(t("إيقاف","Stop"),v->close());
        status=label("");
        label("© Eng. Hayder Fuad\n+967776797221\nasydalwr@gmail.com\nhttps://github.com/asydalwr");
    }
    void close(){try{if(active!=null)active.close();}catch(IOException ignored){}}
    protected void onDestroy(){close();super.onDestroy();}
    interface Job{void run()throws Exception;}
    void show(String text){runOnUiThread(()->status.setText(text));}
    void work(Job j){
        if(busy)return;busy=true;send.setEnabled(false);receive.setEnabled(false);
        show("…");
        new Thread(()->{
            try{j.run();show(t("تم النقل والتحقق","Transfer verified"));}
            catch(Exception e){show(t("توقف النقل","Transfer stopped")+" • "+e.getClass().getSimpleName());}
            finally{busy=false;runOnUiThread(()->{send.setEnabled(true);receive.setEnabled(true);});}
        }).start();
    }
    protected void onActivityResult(int request,int result,Intent data){
        super.onActivityResult(request,result,data);
        if(result==RESULT_OK&&data!=null)work(()->upload(data.getData()));
    }
    static String hex(byte[] bytes){
        StringBuilder b=new StringBuilder();for(byte x:bytes)b.append(String.format(Locale.US,"%02x",x&255));return b.toString();
    }
    static void frame(DataOutputStream out,byte[] bytes,int n)throws Exception{
        if(n<0||n>BLOCK)throw new IOException();out.writeInt(n);out.write(bytes,0,n);out.flush();
    }
    static void control(DataOutputStream out,JSONObject j)throws Exception{
        byte[] data=j.toString().getBytes(UTF_8);frame(out,data,data.length);
    }
    static byte[] read(DataInputStream in)throws IOException{
        int n=in.readInt();if(n<1||n>BLOCK)throw new IOException();
        byte[] b=new byte[n];in.readFully(b);return b;
    }
    static JSONObject json(DataInputStream in)throws Exception{return new JSONObject(new String(read(in),UTF_8));}
    static String host()throws Exception{
        for(NetworkInterface nic:Collections.list(NetworkInterface.getNetworkInterfaces()))
            for(InetAddress ip:Collections.list(nic.getInetAddresses()))
                if(ip instanceof Inet4Address&&ip.isSiteLocalAddress())return ip.getHostAddress();
        throw new IOException();
    }
    void upload(Uri uri)throws Exception{
        String name="file.bin";
        try(android.database.Cursor c=getContentResolver().query(uri,null,null,null,null)){
            if(c!=null&&c.moveToFirst())name=c.getString(c.getColumnIndexOrThrow("_display_name"));
        }
        if(!safe(name))throw new IOException();
        byte[] buf=new byte[BLOCK];long size=0;
        MessageDigest digest=MessageDigest.getInstance("SHA-256");
        try(InputStream file=getContentResolver().openInputStream(uri)){
            int n;while((n=file.read(buf))>0){size+=n;digest.update(buf,0,n);}
        }
        JSONObject item=new JSONObject().put("kind","files").put("path",name).put("size",size).put("mtime",System.currentTimeMillis()/1000).put("sha256",hex(digest.digest()));
        String sid=UUID.randomUUID().toString();
        KeyStore ks=KeyStore.getInstance("AndroidKeyStore");ks.load(null);
        KeyPairGenerator gen=KeyPairGenerator.getInstance("EC","AndroidKeyStore");
        gen.initialize(new KeyGenParameterSpec.Builder(sid,KeyProperties.PURPOSE_SIGN|KeyProperties.PURPOSE_VERIFY).setDigests(KeyProperties.DIGEST_SHA256).build());
        gen.generateKeyPair();
        try{
            // Only this session's identity may be presented.
            X509Certificate cert=(X509Certificate)ks.getCertificate(sid);
            PrivateKey key=(PrivateKey)ks.getKey(sid,null);
            X509ExtendedKeyManager km=new X509ExtendedKeyManager(){
                public String chooseServerAlias(String type,Principal[] p,Socket s){return "EC".equals(type)?sid:null;}
                public String chooseEngineServerAlias(String type,Principal[] p,SSLEngine e){return "EC".equals(type)?sid:null;}
                public String[] getServerAliases(String type,Principal[] p){return new String[]{sid};}
                public PrivateKey getPrivateKey(String alias){return key;}
                public X509Certificate[] getCertificateChain(String alias){return new X509Certificate[]{cert};}
                public String[] getClientAliases(String type,Principal[] p){return null;}
                public String chooseClientAlias(String[] types,Principal[] p,Socket s){return null;}
            };
            SSLContext ctx=SSLContext.getInstance("TLSv1.3");ctx.init(new KeyManager[]{km},null,null);
            long exp=System.currentTimeMillis()/1000+300;
            JSONObject pair=new JSONObject().put("v",1).put("sid",sid).put("host",host()).put("port",PORT).put("exp",exp).put("fp",hex(digest.digest(cert.getEncoded())));
            String pin=String.format(Locale.US,"%06d",new SecureRandom().nextInt(1000000));
            try(SSLServerSocket server=(SSLServerSocket)ctx.getServerSocketFactory().createServerSocket(PORT)){
                active=server;server.setEnabledProtocols(new String[]{"TLSv1.3"});
                show("HM1:"+Base64.getUrlEncoder().withoutPadding().encodeToString(pair.toString().getBytes(UTF_8))+"\n\n"+pin);
                for(int tries=0;tries<3;tries++){
                    long left=exp*1000-System.currentTimeMillis();if(left<=0)break;
                    server.setSoTimeout((int)left);
                    try(SSLSocket s=(SSLSocket)server.accept()){
                        active=s;s.setSoTimeout(60000);
                        DataInputStream in=new DataInputStream(s.getInputStream());DataOutputStream out=new DataOutputStream(s.getOutputStream());
                        JSONObject hello=json(in);
                        if(!sid.equals(hello.getString("sid"))||!pin.equals(hello.getString("code"))||System.currentTimeMillis()>=exp*1000){Thread.sleep(1500);active=server;continue;}
                        control(out,new JSONObject().put("manifest",new JSONArray().put(item)));
                        if(!json(in).getBoolean("accept"))throw new IOException();
                        try(InputStream file=getContentResolver().openInputStream(uri)){
                            int n;while((n=file.read(buf))>0)frame(out,buf,n);
                        }
                        if(!json(in).getBoolean("verified"))throw new IOException();
                        return;
                    }
                }
                throw new SecurityException();
            }
        }finally{ks.deleteEntry(sid);}
    }
    static boolean safe(String name){return name.matches("[\\p{L}\\p{N}\\p{M} _().+-]{1,180}")&&!name.endsWith(".")&&!name.endsWith(" ");}
    void download(String text,String pin)throws Exception{
        if(!text.startsWith("HM1:")||!pin.matches("[0-9]{6}"))throw new SecurityException();
        JSONObject p=new JSONObject(new String(Base64.getUrlDecoder().decode(text.substring(4)),UTF_8));
        long left=p.getLong("exp")-System.currentTimeMillis()/1000;
        String ip=p.getString("host");
        if(left<=0||left>300||p.getInt("v")!=1||p.getInt("port")!=PORT||!ip.matches("[0-9.]+")||!InetAddress.getByName(ip).isSiteLocalAddress())throw new SecurityException();
        String fp=p.getString("fp");
        SSLContext ctx=SSLContext.getInstance("TLSv1.3");
        ctx.init(null,new TrustManager[]{new X509TrustManager(){
            public void checkServerTrusted(X509Certificate[] chain,String type)throws CertificateException{
                try{if(!fp.equals(hex(MessageDigest.getInstance("SHA-256").digest(chain[0].getEncoded()))))throw new CertificateException();}
                catch(Exception e){throw new CertificateException(e);}
            }
            public void checkClientTrusted(X509Certificate[] c,String t)throws CertificateException{throw new CertificateException();}
            public X509Certificate[] getAcceptedIssuers(){return new X509Certificate[0];}
        }},null);
        try(SSLSocket s=(SSLSocket)ctx.getSocketFactory().createSocket()){
            active=s;s.connect(new InetSocketAddress(ip,PORT),10000);s.setSoTimeout(60000);s.setEnabledProtocols(new String[]{"TLSv1.3"});s.startHandshake();
            DataInputStream in=new DataInputStream(s.getInputStream());DataOutputStream out=new DataOutputStream(s.getOutputStream());
            control(out,new JSONObject().put("sid",p.getString("sid")).put("code",pin));
            JSONObject item=json(in).getJSONArray("manifest").getJSONObject(0);
            long size=item.getLong("size");String name=item.getString("path");
            if(!safe(name)||!"files".equals(item.getString("kind"))||size<0||size>android.os.Environment.getExternalStorageDirectory().getUsableSpace())throw new IOException();
            CompletableFuture<Boolean> answer=new CompletableFuture<>();
            long bytes=size;
            runOnUiThread(()->new AlertDialog.Builder(this).setTitle(t("حفظ في التنزيلات؟","Save to Downloads?")).setMessage(name+"\n"+bytes+" B").setPositiveButton(android.R.string.ok,(d,i)->answer.complete(true)).setNegativeButton(android.R.string.cancel,(d,i)->answer.complete(false)).setOnCancelListener(d->answer.complete(false)).show());
            if(!answer.get(50,TimeUnit.SECONDS))throw new IOException();
            ContentValues values=new ContentValues();values.put("_display_name",name);values.put("is_pending",1);
            ContentResolver resolver=getContentResolver();Uri uri=resolver.insert(android.provider.MediaStore.Downloads.EXTERNAL_CONTENT_URI,values);
            if(uri==null)throw new IOException();
            try{
                control(out,new JSONObject().put("accept",true));
                MessageDigest digest=MessageDigest.getInstance("SHA-256");
                try(OutputStream file=resolver.openOutputStream(uri)){
                    while(size>0){byte[] b=read(in);size-=b.length;if(size<0)throw new IOException();file.write(b);digest.update(b);}
                }
                if(!hex(digest.digest()).equals(item.getString("sha256")))throw new IOException();
                values.clear();values.put("is_pending",0);if(resolver.update(uri,values,null,null)!=1)throw new IOException();
            }catch(Exception e){resolver.delete(uri,null,null);throw e;}
            control(out,new JSONObject().put("verified",true));
        }
    }
}
