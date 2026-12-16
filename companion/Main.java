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
    volatile boolean busy, stopped;
    ProgressBar progress;
    long lastUpdate;
    void checkStop()throws InterruptedIOException{if(stopped)throw new InterruptedIOException();}
    void report(long done,long total,long start,String name)throws IOException{
        checkStop();
        long now=android.os.SystemClock.elapsedRealtime();
        if(done<total && now-lastUpdate<250)return;
        lastUpdate=now;
        int percent=total==0?100:(int)(100.0*done/total);
        String speed=String.format(Locale.US,"%.2f MiB/s",done*1000.0/Math.max(1,now-start)/1048576);
        runOnUiThread(()->{progress.setProgress(percent);status.setText(name+"\n"+percent+"%  •  "+speed);});
    }
    volatile Closeable active;
    String t(String ar,String en){return Locale.getDefault().getLanguage().equals("en")?en:ar;}
    TextView label(String s){
        TextView v=new TextView(this);v.setText(s);v.setTextSize(17);v.setTextIsSelectable(true);v.setPadding(0,16,0,16);panel.addView(v);return v;
    }
    Button button(String s,View.OnClickListener action){
        Button b=new Button(this);b.setText(s);b.setAllCaps(false);b.setTextColor(0xffffffff);
        b.setBackgroundTintList(android.content.res.ColorStateList.valueOf(0xff6944bb));b.setOnClickListener(action);panel.addView(b);return b;
    }
    public void onCreate(Bundle state){
        super.onCreate(state);
        ScrollView scroll=new ScrollView(this);
        panel=new LinearLayout(this);panel.setOrientation(LinearLayout.VERTICAL);panel.setPadding(45,80,45,50);
        panel.setBackgroundColor(0xff151327);
        panel.setLayoutDirection(t("ar","en").equals("ar")?View.LAYOUT_DIRECTION_RTL:View.LAYOUT_DIRECTION_LTR);
        scroll.addView(panel);setContentView(scroll);
        label("H-mobileEdite   •   1.1.0").setTextSize(26);
        label(t("على شبكة موثوقة، اختر ملفاتك أو أدخل بيانات الاقتران من هاتف المرسل مباشرة.","On a trusted LAN, choose files or enter pairing details directly from the sender."));
        send=button(t("اختيار ملفات للإرسال","Choose files to send"),v->startActivityForResult(new Intent(Intent.ACTION_OPEN_DOCUMENT).putExtra(Intent.EXTRA_ALLOW_MULTIPLE,true).setType("*/*").addCategory(Intent.CATEGORY_OPENABLE),1));
        payload=new EditText(this);payload.setHint("HM1:…");panel.addView(payload);
        code=new EditText(this);code.setHint(t("الرمز","Code"));code.setInputType(2);panel.addView(code);
        receive=button(t("استقبال","Receive"),v->{
            String pair=payload.getText().toString().trim(),pin=code.getText().toString();
            work(()->download(pair,pin));
        });
        button(t("إيقاف","Stop"),v->close());
        progress=new ProgressBar(this,null,android.R.attr.progressBarStyleHorizontal);
        panel.addView(progress);
        status=label("");
        status.setTextDirection(View.TEXT_DIRECTION_LTR);
        label("© Eng. Hayder Fuad\n+967776797221\nasydalwr@gmail.com\nhttps://github.com/asydalwr");
    }
    void close(){stopped=true;try{if(active!=null)active.close();}catch(IOException ignored){}}
    protected void onDestroy(){close();super.onDestroy();}
    interface Job{void run()throws Exception;}
    void show(String text){runOnUiThread(()->status.setText(text));}
    void work(Job j){
        if(busy)return;busy=true;stopped=false;progress.setProgress(0);send.setEnabled(false);receive.setEnabled(false);
        show("…");
        new Thread(()->{
            try{j.run();show(t("تم النقل والتحقق","Transfer verified"));}
            catch(Exception e){show(t("توقف النقل","Transfer stopped")+" • "+e.getClass().getSimpleName());}
            finally{busy=false;runOnUiThread(()->{send.setEnabled(true);receive.setEnabled(true);});}
        }).start();
    }
    protected void onActivityResult(int request,int result,Intent data){
        super.onActivityResult(request,result,data);
        if(result!=RESULT_OK||data==null)return;
        List<Uri> files=new ArrayList<>();
        ClipData clip=data.getClipData();
        if(clip!=null){
            for(int i=0;i<clip.getItemCount();i++)files.add(clip.getItemAt(i).getUri());
        }else if(data.getData()!=null)files.add(data.getData());
        if(files.size()>100||files.isEmpty()){show(t("اختر من ملف واحد إلى ١٠٠ ملف","Select 1 to 100 files"));return;}
        work(()->upload(files));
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
    JSONObject describe(Uri uri)throws Exception{
        String name="file.bin";
        try(android.database.Cursor c=getContentResolver().query(uri,null,null,null,null)){
            if(c!=null&&c.moveToFirst())name=c.getString(c.getColumnIndexOrThrow("_display_name"));
        }
        if(!safe(name))throw new IOException();
        byte[] buf=new byte[BLOCK];long size=0;
        MessageDigest digest=MessageDigest.getInstance("SHA-256");
        try(InputStream file=getContentResolver().openInputStream(uri)){
            int n;while((n=file.read(buf))>0){checkStop();size+=n;digest.update(buf,0,n);}
        }
        return new JSONObject().put("kind","files").put("path",name).put("size",size).put("mtime",System.currentTimeMillis()/1000).put("sha256",hex(digest.digest()));
    }
    void upload(List<Uri> files)throws Exception{
        JSONArray items=new JSONArray();
        long total=0;
        byte[] buf=new byte[BLOCK];
        MessageDigest digest=MessageDigest.getInstance("SHA-256");
        for(Uri uri:files){
            checkStop();
            show(t("تجهيز الملفات ","Preparing files ")+(items.length()+1)+"/"+files.size());
            JSONObject item=describe(uri);
            total=Math.addExact(total,item.getLong("size"));
            items.put(item);
        }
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
                active=server;checkStop();server.setEnabledProtocols(new String[]{"TLSv1.3"});
                show("HM1:"+Base64.getUrlEncoder().withoutPadding().encodeToString(pair.toString().getBytes(UTF_8))+"\n\n"+pin);
                for(int tries=0;tries<3;tries++){
                    long left=exp*1000-System.currentTimeMillis();if(left<=0)break;
                    server.setSoTimeout((int)left);
                    try(SSLSocket s=(SSLSocket)server.accept()){
                        active=s;s.setSoTimeout(60000);
                        DataInputStream in=new DataInputStream(s.getInputStream());DataOutputStream out=new DataOutputStream(s.getOutputStream());
                        JSONObject hello=json(in);
                        if(!sid.equals(hello.getString("sid"))||!pin.equals(hello.getString("code"))||System.currentTimeMillis()>=exp*1000){Thread.sleep(1500);active=server;continue;}
                        if(files.size()>1&&!hello.optBoolean("batch"))throw new IOException("Receiver requires update");
                        control(out,new JSONObject().put("manifest",items));
                        if(!json(in).getBoolean("accept"))throw new IOException();
                        long sent=0,start=android.os.SystemClock.elapsedRealtime();
                        for(int i=0;i<files.size();i++){
                            JSONObject item=items.getJSONObject(i);
                            long leftBytes=item.getLong("size");
                            try(InputStream file=getContentResolver().openInputStream(files.get(i))){
                                while(leftBytes>0){
                                    checkStop();
                                    int n=file.read(buf,0,(int)Math.min(leftBytes,BLOCK));
                                    if(n<=0)throw new EOFException();
                                    frame(out,buf,n);leftBytes-=n;sent+=n;
                                    report(sent,total,start,item.getString("path"));
                                }
                            }
                            if(!json(in).getBoolean("verified"))throw new IOException();
                        }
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
            control(out,new JSONObject().put("sid",p.getString("sid")).put("code",pin).put("batch",true));
            JSONArray items=json(in).getJSONArray("manifest");
            if(items.length()<1||items.length()>100)throw new IOException();
            long total=0;
            StringBuilder summary=new StringBuilder();
            for(int i=0;i<items.length();i++){
                JSONObject item=items.getJSONObject(i);
                String name=item.getString("path");
                long size=item.getLong("size");
                if(!safe(name)||!"files".equals(item.getString("kind"))||size<0||!item.getString("sha256").matches("[a-fA-F0-9]{64}"))throw new IOException();
                total=Math.addExact(total,size);
                summary.append(name).append(" • ").append(android.text.format.Formatter.formatFileSize(this,size)).append("\n");
            }
            if(total>android.os.Environment.getExternalStorageDirectory().getUsableSpace())throw new IOException();
            summary.append(android.text.format.Formatter.formatFileSize(this,total));
            CompletableFuture<Boolean> answer=new CompletableFuture<>();
            runOnUiThread(()->new AlertDialog.Builder(this).setTitle(t("حفظ في التنزيلات؟","Save to Downloads?")).setMessage(summary.toString()).setPositiveButton(android.R.string.ok,(d,i)->answer.complete(true)).setNegativeButton(android.R.string.cancel,(d,i)->answer.complete(false)).setOnCancelListener(d->answer.complete(false)).show());
            if(!answer.get(50,TimeUnit.SECONDS))throw new IOException();
            checkStop();
            control(out,new JSONObject().put("accept",true));
            long received=0,start=android.os.SystemClock.elapsedRealtime();
            for(int i=0;i<items.length();i++){
                checkStop();
                JSONObject item=items.getJSONObject(i);
                long size=item.getLong("size");
                String name=item.getString("path");
            ContentValues values=new ContentValues();values.put("_display_name",name);values.put("is_pending",1);
            ContentResolver resolver=getContentResolver();Uri uri=resolver.insert(android.provider.MediaStore.Downloads.EXTERNAL_CONTENT_URI,values);
            if(uri==null)throw new IOException();
            try{
                MessageDigest digest=MessageDigest.getInstance("SHA-256");
                try(OutputStream file=resolver.openOutputStream(uri)){
                    while(size>0){byte[] b=read(in);size-=b.length;if(size<0)throw new IOException();file.write(b);digest.update(b);received+=b.length;report(received,total,start,name);}
                }
                if(!hex(digest.digest()).equals(item.getString("sha256")))throw new IOException();
                values.clear();values.put("is_pending",0);if(resolver.update(uri,values,null,null)!=1)throw new IOException();
            }catch(Exception e){resolver.delete(uri,null,null);throw e;}
            control(out,new JSONObject().put("verified",true));
            }
        }
    }
}
