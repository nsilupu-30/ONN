import android.content.Context;
import android.content.pm.*;
import android.graphics.*;
import android.graphics.drawable.Drawable;
import android.os.Looper;
import android.util.Base64;
import java.io.ByteArrayOutputStream;

// Read public launcher assets as the already authorized ADB shell.
public class Icons {
    public static void main(String[] ids) throws Exception {
        Looper.prepareMainLooper();
        Class<?> at=Class.forName("android.app.ActivityThread");
        Object thread=at.getMethod("systemMain").invoke(null);
        Context ctx=(Context)at.getMethod("getSystemContext").invoke(thread);
        PackageManager pm=ctx.getPackageManager();
        for(String id:ids) {
            try {
                ApplicationInfo app=pm.getApplicationInfo(id,0);
                Drawable d=app.loadIcon(pm);
                Bitmap bmp=Bitmap.createBitmap(128,128,Bitmap.Config.ARGB_8888);
                d.setBounds(0,0,128,128);
                d.draw(new Canvas(bmp));
                ByteArrayOutputStream bytes=new ByteArrayOutputStream();
                bmp.compress(Bitmap.CompressFormat.PNG,100,bytes);
                System.out.println(id+"|"+app.loadLabel(pm).toString().replaceAll("[\\r\\n|]"," ")+"|"+Base64.encodeToString(bytes.toByteArray(),Base64.NO_WRAP));
            } catch(Exception e) { System.err.println(id+": "+e); }
        }
        System.exit(0);
    }
}
