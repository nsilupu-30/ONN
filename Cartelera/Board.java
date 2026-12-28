package local.onn.cartelera;

import android.app.*;
import android.content.*;
import android.content.pm.*;
import android.graphics.*;
import android.graphics.drawable.*;
import android.net.Uri;
import android.os.Bundle;
import android.text.TextUtils;
import android.util.*;
import android.util.Base64;
import android.view.*;
import android.widget.*;
import java.io.InputStream;
import java.net.*;
import java.nio.charset.StandardCharsets;
import java.util.*;
import java.util.concurrent.*;
import org.json.*;

public class Board extends Activity {
    static final int WHITE=0xffffffff, DIM=0xffb7b8c9, DARK=0xff0a0b10, ICE=0xffffffff, PANEL=0xff12141e;
    static final int RED=0xffff244b, BLUE=0xff60a5fa;
    static final List<String> APP_ORDER=Arrays.asList(
        "live.playerpro","tv.pluto.android","com.android.mgstv",
        "com.google.android.youtube.tv","org.smarttube.stable","app.netmirror.newtv");
    static final Set<String> HIDDEN_APPS=new HashSet<>(Arrays.asList(
        "app.revanced.android.gms","com.liskovsoft.videomanager"));
    final LruCache<String,Bitmap> backgrounds=new LruCache<>(3);
    final ExecutorService pool=Executors.newFixedThreadPool(3);
    final LruCache<String,Bitmap> pictures=new LruCache<>(20);
    final Map<String,String> previews=new ConcurrentHashMap<>();
    final List<JSONObject> titles=new ArrayList<>();
    SharedPreferences history;
    JSONArray rows;
    LinearLayout body;
    ScrollView page;
    TextView home;
    float unit;
    boolean secondary;
    Dialog detail;
    static final long PREVIEW_MS=2000;
    LinearLayout rootView;
    final android.os.Handler timer=new android.os.Handler(android.os.Looper.getMainLooper());
    Runnable pending;
    void cancelPreview(){
        if(pending!=null)timer.removeCallbacks(pending);
        pending=null;
    }

    // El lienzo de referencia de Android TV mide 960 × 540.
    int u(int value){return Math.round(value*unit);}
    LinearLayout stack(boolean vertical){
        LinearLayout box=new LinearLayout(this);
        box.setOrientation(vertical?LinearLayout.VERTICAL:LinearLayout.HORIZONTAL);
        return box;
    }
    GradientDrawable shape(int color,int radius){
        GradientDrawable bg=new GradientDrawable();
        bg.setColor(color);bg.setCornerRadius(u(radius));return bg;
    }
    TextView label(String value,int size,int color){
        TextView t=new TextView(this);
        t.setText(value);t.setTextColor(color);t.setTextSize(TypedValue.COMPLEX_UNIT_PX,u(size));
        t.setGravity(Gravity.CENTER_VERTICAL);t.setSingleLine();t.setEllipsize(TextUtils.TruncateAt.END);
        return t;
    }
    GradientDrawable glass(int radius){
        GradientDrawable bg=shape(0x24ffffff,radius);
        bg.setStroke(u(1),0x38ffffff);
        return bg;
    }
    TextView button(LinearLayout box,String name,Runnable action){
        TextView b=label(name,15,WHITE);
        b.setPadding(u(14),0,u(14),0);b.setGravity(Gravity.CENTER);
        b.setDefaultFocusHighlightEnabled(false);
        b.setFocusable(true);b.setOnClickListener(v->action.run());
        b.setOnFocusChangeListener((v,f)->{
            b.setBackground(f?shape(ICE,8):glass(8));
            b.setTextColor(f?DARK:WHITE);
            float s=f?1.05f:1f;
            v.animate().scaleX(s).scaleY(s).setDuration(140).start();
        });
        b.setBackground(glass(8));
        LinearLayout.LayoutParams p=new LinearLayout.LayoutParams(-2,u(40));
        p.rightMargin=u(8);box.addView(b,p);return b;
    }
    void heading(String name){
        heading(name,false);
    }
    void heading(String name,boolean explore){
        LinearLayout row=stack(false);
        row.setGravity(Gravity.CENTER_VERTICAL);
        row.setPadding(u(38),u(10),u(36),u(2));
        TextView t=label(name,18,WHITE);t.setTypeface(Typeface.DEFAULT_BOLD);
        row.addView(t);
        if(explore){
            TextView more=label("  Ver todo ›",13,BLUE);
            more.setTypeface(Typeface.DEFAULT_BOLD);
            row.addView(more);
        }
        body.addView(row,-1,u(38));
    }
    LinearLayout rail(){
        HorizontalScrollView scroller=new HorizontalScrollView(this);
        scroller.setHorizontalScrollBarEnabled(false);scroller.setFocusable(false);
        scroller.setClipChildren(false);scroller.setClipToPadding(false);
        LinearLayout line=stack(false);
        line.setClipChildren(false);line.setClipToPadding(false);
        line.setPadding(u(32),0,u(36),0);
        scroller.addView(line);body.addView(scroller,-1,-2);
        return line;
    }
    TextView nav(LinearLayout bar,String name,Runnable action){
        TextView b=button(bar,name,action);
        b.setBackground(null);b.setTextColor(DIM);
        b.setPadding(u(12),0,u(12),0);
        b.setOnFocusChangeListener((v,f)->{
            b.setTextColor(f?WHITE:DIM);
            b.setBackground(f?shape(0x33ffffff,18):null);
            float s=f?1.05f:1f;
            v.animate().scaleX(s).scaleY(s).setDuration(130).start();
        });
        return b;
    }
    void header(LinearLayout root){
        LinearLayout bar=stack(false);
        bar.setBackgroundColor(Color.TRANSPARENT);
        bar.setPadding(u(38),0,u(30),0);bar.setGravity(Gravity.CENTER_VERTICAL);
        TextView brand=label("Mi cartelera",23,RED);
        brand.setTypeface(Typeface.create("sans-serif-black",Typeface.BOLD));
        brand.setLetterSpacing(-.045f);bar.addView(brand);
        bar.addView(new Space(this),u(18),1);
        home=nav(bar,"Inicio",this::startPage);
        nav(bar,"TV en vivo",()->category("TV en vivo"));
        nav(bar,"Películas",()->category("Películas"));
        nav(bar,"YouTube",()->category("YouTube"));
        nav(bar,"Apps",()->{reset(true);apps();});
        nav(bar,"Mi lista",()->selection(null));
        nav(bar,"Buscar",this::search);
        nav(bar,"Ajustes",()->{
            try{startActivity(new Intent(android.provider.Settings.ACTION_SETTINGS));}
            catch(ActivityNotFoundException e){notice("Ajustes no disponibles");}
        });
        TextClock clock=new TextClock(this);
        clock.setTextColor(DIM);clock.setTextSize(TypedValue.COMPLEX_UNIT_PX,u(14));
        clock.setGravity(Gravity.END|Gravity.CENTER_VERTICAL);
        bar.addView(clock,new LinearLayout.LayoutParams(0,u(40),1));
        root.addView(bar,-1,u(58));
    }
    String kind(JSONObject item){
        String app=item.optString("app");
        if(app.equals("live.playerpro")||app.equals("tv.pluto.android")||app.equals("com.android.mgstv"))return "TV en vivo";
        if(app.equals("org.smarttube.stable")||app.equals("com.google.android.youtube.tv"))return "YouTube";
        if(app.equals("app.netmirror.newtv"))return "Películas";
        String path=Uri.parse(item.optString("url")).getPath();
        if(path!=null&&path.matches(".*/(show|series|tv)/.*"))return "Series";
        if(path!=null&&path.matches(".*/(movie|movies|film)/.*"))return "Películas";
        return "";
    }
    void category(String name){
        reset(true);
        List<JSONObject> list=new ArrayList<>();
        for(JSONObject item:titles)if(kind(item).equals(name))list.add(item);
        if(list.isEmpty())heading("Sin títulos de esta categoría en tu cartelera");
        else results(name,list);
    }
    void reset(boolean other){
        cancelPreview();
        home.setNextFocusDownId(View.NO_ID);
        secondary=other;body.removeAllViews();page.scrollTo(0,0);
    }
    void startPage(){
        reset(false);
        if(!titles.isEmpty()){
            TextView play=featured(titles.get(0));
            suggestions();
            play.setNextFocusDownId(body.findViewWithTag("primera").getId());
        }
        apps();
        if(titles.isEmpty())heading("Añade títulos desde Onn Control Center.");
        for(int i=0;i<rows.length();i++)shelf(rows.optJSONObject(i));
        home.requestFocus();
    }
    int bitmapColor(Bitmap b){
        if(b==null)return 0xff1e2436;
        int w=b.getWidth(),h=b.getHeight(),best=0xff1e2436;
        float bestScore=0;float[] hsv=new float[3];
        for(int y=h/6;y<h*5/6;y+=Math.max(1,h/12))
            for(int x=w/6;x<w*5/6;x+=Math.max(1,w/12)){
                int px=b.getPixel(x,y);
                Color.colorToHSV(px,hsv);
                float score=hsv[1]*hsv[2];
                if(hsv[2]>0.2f&&score>bestScore){bestScore=score;best=px;}
            }
        return best;
    }
    void applyAmbient(Bitmap pic){
        if(rootView==null||pic==null)return;
        int c=bitmapColor(pic);
        int top=(c&0x00ffffff)|0x55000000;
        int mid=(c&0x00ffffff)|0x20000000;
        GradientDrawable bg=new GradientDrawable(GradientDrawable.Orientation.TOP_BOTTOM,new int[]{top,mid,DARK,DARK});
        rootView.setBackground(bg);
    }
    TextView featured(JSONObject item){
        FrameLayout card=new FrameLayout(this);
        card.setBackground(shape(PANEL,16));card.setClipToOutline(true);

        ImageView art=new ImageView(this);
        art.setScaleType(ImageView.ScaleType.CENTER_CROP);
        card.addView(art,-1,-1);

        String url=item.optString("art");
        Bitmap cached=pictures.get(url);
        if(cached!=null){art.setImageBitmap(cached);applyAmbient(cached);}
        else if(url.matches("https://(is[0-9]+-ssl\\.mzstatic\\.com|i\\.ytimg\\.com|cdn\\.myanimelist\\.net)/.+")){
            pool.execute(()->{
                try{
                    HttpURLConnection c=(HttpURLConnection)new URL(url).openConnection();
                    c.setConnectTimeout(4000);c.setReadTimeout(6000);c.setInstanceFollowRedirects(false);
                    try(InputStream input=c.getInputStream()){
                        Bitmap pic=BitmapFactory.decodeStream(input);
                        if(pic!=null){
                            pictures.put(url,pic);
                            art.post(()->{art.setImageBitmap(pic);applyAmbient(pic);});
                        }
                    }finally{c.disconnect();}
                }catch(Exception ignored){}
            });
        }

        // Tras 2 segundos: video corto si hay trailer directo, o vista previa cinematográfica animada.
        String trailer=item.optString("trailer");
        timer.postDelayed(()->{
            if(isFinishing()||!card.isAttachedToWindow())return;
            if(trailer.startsWith("https://")){
                VideoView vv=new VideoView(this);
                vv.setAlpha(0f);
                card.addView(vv,1,new FrameLayout.LayoutParams(-1,-1));
                vv.setOnPreparedListener(mp->{
                    mp.setVolume(0f,0f);mp.setLooping(true);
                    vv.start();vv.animate().alpha(1f).setDuration(400).start();
                });
                vv.setOnErrorListener((mp,w,e)->true);
                vv.setVideoURI(Uri.parse(trailer));
            }else{
                art.animate().scaleX(1.10f).scaleY(1.10f).translationX(-u(12)).setDuration(9000).start();
            }
        },PREVIEW_MS);

        View vignette=new View(this);
        vignette.setBackground(new GradientDrawable(GradientDrawable.Orientation.TOP_BOTTOM,
            new int[]{0x180a0b10,0x100a0b10,0x780a0b10,0xdc0a0b10}));
        card.addView(vignette,-1,-1);

        LinearLayout copy=stack(true);
        copy.setGravity(Gravity.BOTTOM);
        copy.setPadding(u(28),0,u(28),u(24));

        TextView title=label(item.optString("title"),44,WHITE);
        title.setTypeface(Typeface.DEFAULT_BOLD);title.setLetterSpacing(-.035f);
        title.setSingleLine(false);title.setMaxLines(2);
        copy.addView(title,u(540),-2);

        LinearLayout metaRow=stack(false);
        metaRow.setGravity(Gravity.CENTER_VERTICAL);
        String category=kind(item);
        String type=category.isEmpty()?"Película":category;
        TextView meta=label(type+"  •  "+item.optString("service")+"  •  ",14,WHITE);
        metaRow.addView(meta);
        TextView pillTag=label("HD · ES",11,DARK);
        pillTag.setTypeface(Typeface.DEFAULT_BOLD);
        pillTag.setPadding(u(7),u(2),u(7),u(2));
        pillTag.setBackground(shape(0xfffacc15,5));
        metaRow.addView(pillTag);
        LinearLayout.LayoutParams mp=new LinearLayout.LayoutParams(-2,-2);
        mp.topMargin=u(6);mp.bottomMargin=u(14);
        copy.addView(metaRow,mp);

        LinearLayout actions=stack(false);copy.addView(actions);
        TextView play=button(actions,"▶   Ver en la app",()->launch(item.optString("app"),item.optString("url"),meta));
        play.setId(View.generateViewId());home.setNextFocusDownId(play.getId());
        play.setPadding(u(22),0,u(22),0);
        play.setBackground(shape(WHITE,22));play.setTextColor(DARK);
        play.setTypeface(Typeface.DEFAULT_BOLD);
        play.setOnFocusChangeListener((v,f)->{
            play.setBackground(shape(f?RED:WHITE,22));play.setTextColor(f?WHITE:DARK);
            float s=f?1.06f:1f;v.animate().scaleX(s).scaleY(s).setDuration(140).start();
        });
        TextView more=button(actions,"Más información",()->details(item));
        more.setPadding(u(20),0,u(20),0);
        more.setBackground(shape(0x88262832,22));more.setTextColor(WHITE);
        more.setOnFocusChangeListener((v,f)->{
            more.setBackground(shape(f?WHITE:0x88262832,22));more.setTextColor(f?DARK:WHITE);
            float s=f?1.06f:1f;v.animate().scaleX(s).scaleY(s).setDuration(140).start();
        });
        card.addView(copy,-1,-1);

        LinearLayout badges=stack(false);
        TextView b1=label("Recién añadido",11,WHITE);
        b1.setPadding(u(10),u(5),u(10),u(5));b1.setBackground(shape(0xaa111218,7));
        LinearLayout.LayoutParams b1p=new LinearLayout.LayoutParams(-2,-2);b1p.rightMargin=u(8);
        badges.addView(b1,b1p);
        TextView b2=label("#1 en Películas",11,WHITE);
        b2.setPadding(u(10),u(5),u(10),u(5));b2.setBackground(shape(0xaa111218,7));
        badges.addView(b2);
        FrameLayout.LayoutParams bp=new FrameLayout.LayoutParams(-2,-2,Gravity.BOTTOM|Gravity.END);
        bp.setMargins(0,0,u(24),u(22));
        card.addView(badges,bp);

        LinearLayout.LayoutParams cp=new LinearLayout.LayoutParams(-1,u(336));
        cp.setMargins(u(34),u(6),u(34),u(10));
        body.addView(card,cp);
        return play;
    }
    int iconColor(Drawable icon){
        Bitmap b=Bitmap.createBitmap(24,24,Bitmap.Config.ARGB_8888);
        Canvas c=new Canvas(b);
        icon.setBounds(0,0,24,24);icon.draw(c);
        int best=0xff90caf9;float bestScore=0;
        float[] hsv=new float[3];
        for(int y=2;y<22;y+=2)for(int x=2;x<22;x+=2){
            int px=b.getPixel(x,y);
            if(Color.alpha(px)<180)continue;
            Color.colorToHSV(px,hsv);
            float score=hsv[1]*hsv[2]*(1f-Math.abs(hsv[2]-0.75f)*0.5f);
            if(hsv[2]>0.25f&&score>bestScore){bestScore=score;best=px;}
        }
        b.recycle();
        return best;
    }
    void appTile(LinearLayout line,Drawable icon,String title,Runnable open){
        int accent=iconColor(icon);
        LinearLayout item=stack(true);
        item.setDefaultFocusHighlightEnabled(false);
        item.setGravity(Gravity.CENTER_HORIZONTAL);
        item.setClipChildren(false);item.setClipToPadding(false);
        if(line.getChildCount()==0){item.setId(View.generateViewId());item.setTag("primera");}
        item.setContentDescription(title);item.setFocusable(true);
        item.setOnClickListener(v->open.run());

        FrameLayout stage=new FrameLayout(this);
        stage.setClipChildren(false);stage.setClipToPadding(false);

        View glow=new View(this);
        GradientDrawable halo=new GradientDrawable(GradientDrawable.Orientation.TOP_BOTTOM,
            new int[]{(accent&0x00ffffff)|0x88000000,(accent&0x00ffffff)|0x24000000,Color.TRANSPARENT});
        halo.setShape(GradientDrawable.OVAL);
        halo.setGradientType(GradientDrawable.RADIAL_GRADIENT);
        halo.setGradientRadius(u(56));
        glow.setBackground(halo);glow.setAlpha(0f);
        stage.addView(glow,new FrameLayout.LayoutParams(u(112),u(112),Gravity.CENTER));

        View ring=new View(this);
        GradientDrawable border=new GradientDrawable();
        border.setShape(GradientDrawable.OVAL);
        border.setColor(Color.TRANSPARENT);
        border.setStroke(u(2),(accent&0x00ffffff)|0xd0000000);
        ring.setBackground(border);ring.setAlpha(0f);
        stage.addView(ring,new FrameLayout.LayoutParams(u(80),u(80),Gravity.CENTER));

        FrameLayout circle=new FrameLayout(this);
        circle.setBackground(shape(0xff202936,44));circle.setClipToOutline(true);
        ImageView image=new ImageView(this);
        image.setImageDrawable(icon);image.setScaleType(ImageView.ScaleType.FIT_CENTER);
        circle.addView(image,-1,-1);
        stage.addView(circle,new FrameLayout.LayoutParams(u(72),u(72),Gravity.CENTER));

        item.addView(stage,new LinearLayout.LayoutParams(u(86),u(86)));

        TextView name=label(title,13,0xff9ea0a6);
        name.setGravity(Gravity.CENTER_HORIZONTAL|Gravity.TOP);
        name.setSingleLine(false);name.setMaxLines(2);
        LinearLayout.LayoutParams np=new LinearLayout.LayoutParams(u(86),-2);
        np.topMargin=u(6);
        item.addView(name,np);

        item.setOnFocusChangeListener((v,f)->{
            float scale=f?1.12f:1f,lift=f?-u(2):0f;
            circle.animate().scaleX(scale).scaleY(scale).translationY(lift).setDuration(150).start();
            ring.animate().scaleX(scale).scaleY(scale).translationY(lift).alpha(f?1f:0f).setDuration(150).start();
            glow.animate().alpha(f?1f:0f).setDuration(180).start();
            name.setTextColor(f?WHITE:0xff9ea0a6);
            name.setTypeface(f?Typeface.DEFAULT_BOLD:Typeface.DEFAULT);
        });

        LinearLayout.LayoutParams lp=new LinearLayout.LayoutParams(u(92),-2);
        lp.setMargins(u(4),u(8),u(4),u(4));
        line.addView(item,lp);
    }
    void apps(){
        heading("Tus apps");
        PackageManager pm=getPackageManager();
        Map<String,String> installed=new LinkedHashMap<>();
        for(String category:new String[]{Intent.CATEGORY_LEANBACK_LAUNCHER,Intent.CATEGORY_LAUNCHER}){
            for(ResolveInfo info:pm.queryIntentActivities(new Intent(Intent.ACTION_MAIN).addCategory(category),0)){
                String id=info.activityInfo.packageName;
                if(!id.equals(getPackageName())&&!HIDDEN_APPS.contains(id))installed.putIfAbsent(id,info.loadLabel(pm).toString());
            }
        }
        List<String> ids=new ArrayList<>(installed.keySet());
        ids.sort(Comparator.comparingInt((String id)->{
                int idx=APP_ORDER.indexOf(id);
                return idx>=0?idx:100;
            })
            .thenComparing(Comparator.comparingInt((String id)->history.getInt(id,0)).reversed())
            .thenComparing(id->installed.get(id),String.CASE_INSENSITIVE_ORDER));
        LinearLayout line=rail();
        line.setPadding(u(32),u(6),u(36),u(8));
        TextView status=caption();
        for(String id:ids){
            Drawable icon;
            try{icon=pm.getApplicationIcon(id);}
            catch(PackageManager.NameNotFoundException e){continue;}
            appTile(line,icon,installed.get(id),()->launch(id,"",status));
        }
    }
    TextView caption(){
        TextView title=label("",15,DIM);
        title.setPadding(u(38),0,u(40),0);body.addView(title,-1,u(20));return title;
    }
    void tile(LinearLayout line,View content,String title,boolean app,TextView caption,Runnable open){
        int radius=app?44:10;
        FrameLayout box=new FrameLayout(this);
        box.setDefaultFocusHighlightEnabled(false);
        if(line.getChildCount()==0){box.setId(View.generateViewId());box.setTag("primera");}
        box.setContentDescription(title);box.setFocusable(true);
        box.setBackground(shape(0xff161926,radius));box.setClipToOutline(true);
        box.addView(content,-1,-1);box.setOnClickListener(v->open.run());
        box.setOnFocusChangeListener((v,f)->{
            GradientDrawable ring=shape(Color.TRANSPARENT,radius);
            if(f)ring.setStroke(u(2),ICE);
            box.setForeground(ring);
            float scale=f?1.065f:1f,lift=f?-u(3):0f;
            v.animate().scaleX(scale).scaleY(scale).translationY(lift).setDuration(150).start();
            if(caption!=null)caption.setText(f?title:"");
            else if(f){
                cancelPreview();
                pending=()->{
                    pending=null;
                    if(v.isFocused()&&v.isAttachedToWindow()&&v.hasWindowFocus()&&!isFinishing())open.run();
                };
                timer.postDelayed(pending,PREVIEW_MS);
            }else cancelPreview();
        });
        LinearLayout.LayoutParams lp=new LinearLayout.LayoutParams(u(app?75:176),u(app?75:99));
        lp.setMargins(u(app?8:7),u(8),u(app?8:7),u(8));
        line.addView(box,lp);
    }
    void renderPoster(ImageView target,Bitmap pic,TextView fallback){
        if(pic==null){
            if(fallback!=null)fallback.setVisibility(View.VISIBLE);
            return;
        }
        // En carteles verticales, conservar la zona superior donde suelen estar las caras.
        if(pic.getHeight()>pic.getWidth()){
            int height=Math.max(1,pic.getWidth()*9/16);
            pic=Bitmap.createBitmap(pic,0,(pic.getHeight()-height)/5,pic.getWidth(),height);
        }
        target.setImageBitmap(pic);
    }
    void poster(ImageView target,String url,TextView fallback){
        if(!url.matches("https://(is[0-9]+-ssl\\.mzstatic\\.com|i\\.ytimg\\.com|cdn\\.myanimelist\\.net)/.+")){
            renderPoster(target,null,fallback);return;
        }
        Bitmap cached=pictures.get(url);
        if(cached!=null){renderPoster(target,cached,fallback);return;}
        pool.execute(()->{
            try{
                HttpURLConnection c=(HttpURLConnection)new URL(url).openConnection();
                c.setConnectTimeout(4000);c.setReadTimeout(6000);c.setInstanceFollowRedirects(false);
                try(InputStream input=c.getInputStream()){
                    Bitmap pic=BitmapFactory.decodeStream(input);
                    if(pic!=null)pictures.put(url,pic);
                    target.post(()->renderPoster(target,pic,fallback));
                }finally{c.disconnect();}
            }catch(Exception ignored){target.post(()->renderPoster(target,null,fallback));}
        });
    }
    // Solo se consulta la página pública de la obra, sin parámetros de cuenta ni de reproducción.
    String appleBackdrop(String url)throws java.io.IOException{
        String pageUrl=url.split("[?#]",2)[0];
        if(!pageUrl.matches("https://tv\\.apple\\.com/[a-z]{2}/(movie|show)/[\\w%.-]+/umc\\.cmc\\.[a-z0-9]+"))return "";
        HttpURLConnection c=(HttpURLConnection)new URL(pageUrl).openConnection();
        c.setConnectTimeout(3500);c.setReadTimeout(4500);c.setInstanceFollowRedirects(false);
        try(java.io.Reader reader=new java.io.InputStreamReader(c.getInputStream(),StandardCharsets.UTF_8)){
            char[] buf=new char[8192];StringBuilder html=new StringBuilder();
            java.util.regex.Pattern wide=java.util.regex.Pattern.compile(
                "https://is\\d+-ssl\\.mzstatic\\.com/image/thumb/[\\w./-]+/1200x675sr-60\\.jpg");
            int count;
            while(html.length()<524288&&(count=reader.read(buf))>0){
                int start=Math.max(0,html.length()-512);
                html.append(buf,0,count);
                java.util.regex.Matcher match=wide.matcher(html).region(start,html.length());
                if(match.find())return match.group();
            }
        }finally{c.disconnect();}
        return "";
    }
    FrameLayout backdrop(JSONObject item){
        FrameLayout frame=new FrameLayout(this);
        String art=item.optString("art"),url=item.optString("url");
        frame.setBackgroundColor(DARK);
        ImageView fallback=new ImageView(this);
        fallback.setScaleType(ImageView.ScaleType.CENTER_CROP);
        frame.addView(fallback,new FrameLayout.LayoutParams(u(558),-1,Gravity.RIGHT));
        Bitmap known=backgrounds.get(url);
        if(known==null)poster(fallback,art,null);
        ImageView wide=new ImageView(this);
        wide.setScaleType(ImageView.ScaleType.CENTER_CROP);
        frame.addView(wide,new FrameLayout.LayoutParams(u(668),u(376),Gravity.RIGHT|Gravity.TOP));
        if(known!=null)wide.setImageBitmap(known);
        else if(url.startsWith("https://tv.apple.com/"))pool.execute(()->{
            try{
                String address=appleBackdrop(url);
                if(address.isEmpty())return;
                HttpURLConnection c=(HttpURLConnection)new URL(address).openConnection();
                c.setConnectTimeout(3500);c.setReadTimeout(5000);c.setInstanceFollowRedirects(false);
                try(InputStream input=c.getInputStream()){
                    Bitmap pic=BitmapFactory.decodeStream(input);
                    if(pic!=null){
                        backgrounds.put(url,pic);
                        wide.post(()->wide.setImageBitmap(pic));
                    }
                }finally{c.disconnect();}
            }catch(java.io.IOException ignored){/* Se conserva la portada del editor. */}
        });
        View shade=new View(this);
        shade.setBackground(new GradientDrawable(GradientDrawable.Orientation.LEFT_RIGHT,
            new int[]{DARK,DARK,DARK,0xcf0a0b10,0x300a0b10,0x000a0b10,0x000a0b10}));
        frame.addView(shade,-1,-1);
        View fade=new View(this);
        fade.setBackground(new GradientDrawable(GradientDrawable.Orientation.TOP_BOTTOM,
            new int[]{0,0,0,0x550a0b10,DARK}));
        frame.addView(fade,-1,-1);
        return frame;
    }
    FrameLayout artwork(JSONObject item){
        FrameLayout frame=new FrameLayout(this);
        ImageView image=new ImageView(this);
        image.setScaleType(ImageView.ScaleType.CENTER_CROP);
        frame.addView(image,-1,-1);
        TextView title=label(item.optString("title"),14,WHITE);
        title.setTypeface(Typeface.DEFAULT_BOLD);
        title.setVisibility(View.GONE);
        title.setGravity(Gravity.CENTER);title.setSingleLine(false);title.setMaxLines(3);
        title.setPadding(u(10),0,u(10),0);
        frame.addView(title,-1,-1);
        String cat=kind(item);
        if(cat.equals("TV en vivo")||item.optString("app").equals("app.netmirror.newtv")){
            TextView tag=label(cat.equals("TV en vivo")?"EN VIVO":"EN ESPAÑOL",9,WHITE);
            tag.setTypeface(Typeface.DEFAULT_BOLD);
            tag.setPadding(u(6),u(2),u(6),u(2));
            tag.setBackground(shape(cat.equals("TV en vivo")?0xffdc2626:0xff2563eb,4));
            FrameLayout.LayoutParams tp=new FrameLayout.LayoutParams(-2,-2,Gravity.TOP|Gravity.START);
            tp.setMargins(u(6),u(6),0,0);
            frame.addView(tag,tp);
        }
        poster(image,item.optString("art"),title);
        return frame;
    }
    void shelf(JSONObject row){
        heading(row.optString("name"),true);
        LinearLayout line=rail();TextView caption=caption();
        JSONArray cards=row.optJSONArray("cards");
        for(int j=0;j<cards.length();j++)card(line,cards.optJSONObject(j));
        String name="Abrir "+row.optString("name");
        TextView t=label(name,15,ICE);t.setGravity(Gravity.CENTER);
        tile(line,t,name,false,caption,()->launch(row.optString("id"),"",caption));
    }
    void card(LinearLayout line,JSONObject item){
        tile(line,artwork(item),item.optString("title"),false,null,()->details(item));
    }
    void results(String heading,List<JSONObject> list){
        heading(heading);LinearLayout line=rail();
        for(JSONObject item:list)card(line,item);
    }
    String key(String type,JSONObject item){return type+":"+item.optString("app")+":"+item.optString("url");}
    boolean marked(String type,JSONObject item){return history.getBoolean(key(type,item),false);}
    void selection(String query){
        reset(true);
        List<JSONObject> found=new ArrayList<>();
        for(JSONObject item:titles){
            if(query==null?marked("list",item):item.optString("title").toLowerCase(Locale.ROOT).contains(query))found.add(item);
        }
        if(!found.isEmpty())results(query==null?"Mi lista":"Resultados de búsqueda",found);
        else heading(query==null?"Mi lista está vacía. Añade títulos desde su ficha.":"Sin resultados en tu cartelera");
    }
    void search(){
        EditText field=new EditText(this);field.setSingleLine();field.setHint("Título");
        new AlertDialog.Builder(this).setTitle("Buscar en Mi cartelera").setView(field)
            .setNegativeButton("Cancelar",null).setPositiveButton("Buscar",(d,w)->
                selection(field.getText().toString().trim().toLowerCase(Locale.ROOT))).show();
    }
    void suggestions(){
        Map<String,Integer> score=new HashMap<>();
        Map<String,String> why=new HashMap<>();
        long latest=0;
        for(JSONObject item:titles){
            String id=item.optString("app");
            score.putIfAbsent(id,history.getInt(id,0));
            long time=history.getLong(item.optString("url"),0);
            if(time>latest){latest=time;why.put(id,"Porque abriste "+item.optString("title"));}
            if(marked("like",item)){
                score.put(id,score.get(id)+4);
                why.put(id,"Porque te interesa "+item.optString("title"));
            }
        }
        List<JSONObject> ranked=new ArrayList<>(titles);
        ranked.sort(Comparator.comparing((JSONObject i)->history.contains(i.optString("url"))||marked("like",i))
            .thenComparing(Comparator.comparingInt((JSONObject i)->score.get(i.optString("app"))).reversed())
            .thenComparing(Comparator.comparingLong((JSONObject i)->history.getLong("recent:"+i.optString("app"),0)).reversed()));
        JSONObject top=ranked.get(0);
        String id=top.optString("app");
        List<JSONObject> related=new ArrayList<>();
        if(why.containsKey(id)){
            for(JSONObject i:ranked)if(id.equals(i.optString("app"))&&!marked("like",i)&&!history.contains(i.optString("url")))related.add(i);
        }
        if(!related.isEmpty())results(why.get(id),related);
        else{
            List<JSONObject> mix=new ArrayList<>();
            Set<String> seen=new HashSet<>();
            for(JSONObject i:ranked)if(seen.add(i.optString("app")))mix.add(i);
            for(JSONObject i:ranked)if(!mix.contains(i))mix.add(i);
            results("Para ti",mix.subList(0,Math.min(10,mix.size())));
        }
        List<JSONObject> recent=new ArrayList<>();
        for(JSONObject i:titles)if(history.contains(i.optString("url")))recent.add(i);
        recent.sort(Comparator.comparingLong((JSONObject i)->history.getLong(i.optString("url"),0)).reversed());
        if(!recent.isEmpty())results("Abiertos recientemente",recent);
    }
    void toggle(LinearLayout bar,JSONObject item,String type,String off,String on){
        TextView b=button(bar,marked(type,item)?on:off,()->{});
        b.setOnClickListener(v->{
            boolean next=!marked(type,item);
            history.edit().putBoolean(key(type,item),next).apply();
            b.setText(next?on:off);
        });
    }
    void details(JSONObject item){
        cancelPreview();
        if(detail!=null&&detail.isShowing())return;
        View origin=getCurrentFocus();
        Dialog dialog=detail=new Dialog(this);
        dialog.requestWindowFeature(Window.FEATURE_NO_TITLE);
        FrameLayout panel=new FrameLayout(this);
        panel.setBackground(shape(PANEL,14));panel.setClipToOutline(true);

        ImageView art=new ImageView(this);
        art.setScaleType(ImageView.ScaleType.CENTER_CROP);
        panel.addView(art,-1,-1);
        poster(art,item.optString("art"),null);
        art.animate().scaleX(1.10f).scaleY(1.10f).setDuration(8000).start();

        FrameLayout videoHost=new FrameLayout(this);
        panel.addView(videoHost,-1,-1);

        View vignette=new View(this);
        vignette.setBackground(new GradientDrawable(GradientDrawable.Orientation.TOP_BOTTOM,
            new int[]{0x180a0b10,0x080a0b10,0x660a0b10,0xe60a0b10}));
        panel.addView(vignette,-1,-1);

        String trailer=item.optString("trailer");
        boolean hasDirect=trailer.startsWith("https://");
        TextView pill=label(hasDirect?"▶ Video en 3 s":"▶ Vista previa",11,WHITE);
        pill.setPadding(u(10),u(4),u(10),u(4));
        pill.setBackground(shape(0xaa000000,12));
        FrameLayout.LayoutParams pp=new FrameLayout.LayoutParams(-2,-2,Gravity.TOP|Gravity.END);
        pp.setMargins(0,u(14),u(16),0);
        panel.addView(pill,pp);

        VideoView[] videoRef=new VideoView[1];
        Runnable tick2=()->{if(detail==dialog&&dialog.isShowing())pill.setText("▶ Video en 2 s");};
        Runnable tick1=()->{if(detail==dialog&&dialog.isShowing())pill.setText("▶ Video en 1 s");};
        Runnable playLater=()->{
            if(detail!=dialog||!dialog.isShowing()||isFinishing()||!hasDirect)return;
            pill.setText("▶ Reproduciendo");
            VideoView vv=videoRef[0]=new VideoView(this);
            vv.setAlpha(0f);
            videoHost.addView(vv,new FrameLayout.LayoutParams(-1,-1,Gravity.CENTER));
            vv.setOnPreparedListener(mp->{
                mp.setVolume(1f,1f);mp.setLooping(true);
                vv.start();vv.animate().alpha(1f).setDuration(350).start();
            });
            vv.setOnErrorListener((mp,w,e)->{
                videoHost.removeAllViews();
                pill.setText("▶ Vista previa");
                return true;
            });
            vv.setVideoURI(Uri.parse(trailer));
        };
        if(hasDirect){
            timer.postDelayed(tick2,1000);
            timer.postDelayed(tick1,2000);
            timer.postDelayed(playLater,3000);
        }

        LinearLayout overlay=stack(true);
        overlay.setGravity(Gravity.BOTTOM);
        overlay.setPadding(u(24),u(20),u(24),u(22));
        TextView title=label(item.optString("title"),32,WHITE);
        title.setTypeface(Typeface.DEFAULT_BOLD);
        title.setSingleLine(false);title.setMaxLines(2);
        overlay.addView(title,-1,-2);
        TextView status=label(item.optString("service"),14,DIM);
        overlay.addView(status,-1,u(30));
        LinearLayout bar=stack(false);
        LinearLayout.LayoutParams barP=new LinearLayout.LayoutParams(-1,-2);
        barP.topMargin=u(6);
        overlay.addView(bar,barP);
        TextView watch=button(bar,"▶  Ver en la app",()->launch(item.optString("app"),item.optString("url"),status));
        watch.setBackground(shape(WHITE,20));watch.setTextColor(DARK);
        watch.setTypeface(Typeface.DEFAULT_BOLD);
        watch.setOnFocusChangeListener((v,f)->{
            watch.setBackground(shape(f?RED:WHITE,20));watch.setTextColor(f?WHITE:DARK);
            float s=f?1.05f:1f;v.animate().scaleX(s).scaleY(s).setDuration(130).start();
        });
        if(kind(item).equals("Películas")||kind(item).equals("Series")){
            button(bar,"Tráiler (ES)",()->{
                try{
                    String q=URLEncoder.encode(item.optString("title")+" trailer español latino","UTF-8");
                    launch("org.smarttube.stable","https://www.youtube.com/results?search_query="+q,status);
                }catch(Exception ignored){}
            });
        }
        toggle(bar,item,"list","Mi lista","Quitar de mi lista");
        toggle(bar,item,"like","Me interesa","Ya me interesa");
        button(bar,"Volver",dialog::dismiss);
        panel.addView(overlay,-1,-1);
        panel.setAlpha(0f);panel.setScaleX(0.92f);panel.setScaleY(0.92f);panel.setTranslationY(u(16));
        dialog.setContentView(panel);
        dialog.getWindow().setBackgroundDrawable(new ColorDrawable(Color.TRANSPARENT));
        dialog.getWindow().setDimAmount(.78f);
        dialog.setOnDismissListener(d->{
            timer.removeCallbacks(tick2);
            timer.removeCallbacks(tick1);
            timer.removeCallbacks(playLater);
            if(videoRef[0]!=null)videoRef[0].stopPlayback();
            if(detail==d)detail=null;
            if(origin!=null&&origin.isAttachedToWindow()){
                origin.requestFocus();
                cancelPreview();
            }
        });
        dialog.show();dialog.getWindow().setLayout(u(690),u(388));
        panel.animate().alpha(1f).scaleX(1f).scaleY(1f).translationY(0f).setDuration(220).start();
        watch.requestFocus();
    }
    void launch(String id,String url,TextView status){
        try{
            PackageManager pm=getPackageManager();
            pm.getApplicationInfo(id,0);
            Intent intent=pm.getLeanbackLaunchIntentForPackage(id);
            if(intent==null)intent=pm.getLaunchIntentForPackage(id);
            if(!url.isEmpty())intent=new Intent(Intent.ACTION_VIEW,Uri.parse(url)).setPackage(id);
            if(intent==null)throw new ActivityNotFoundException();
            startActivity(intent);
            SharedPreferences.Editor edit=history.edit().putInt(id,history.getInt(id,0)+1)
                .putLong("recent:"+id,System.currentTimeMillis());
            if(!url.isEmpty())edit.putLong(url,System.currentTimeMillis());
            edit.apply();
        }catch(PackageManager.NameNotFoundException e){status.setText("La app no está instalada.");}
        catch(Exception e){status.setText("La app no admite este acceso.");}
    }
    JSONArray parse(String json)throws JSONException{
        JSONArray data=new JSONArray(json);
        for(int i=0;i<data.length();i++){
            JSONObject row=data.getJSONObject(i);
            String id=row.getString("id");
            if(!id.matches("[A-Za-z0-9_.]+")||id.equals(getPackageName()))throw new JSONException("App inválida");
            JSONArray cards=row.getJSONArray("cards");
            for(int j=0;j<cards.length();j++){
                JSONObject item=cards.getJSONObject(j);
                String rawUrl=item.optString("url");
                if(item.getString("title").trim().isEmpty())throw new JSONException("Título inválido");
                if(!rawUrl.isEmpty()){
                    Uri link=Uri.parse(rawUrl);
                    if(!"https".equals(link.getScheme())||TextUtils.isEmpty(link.getHost()))
                        throw new JSONException("Enlace inválido");
                }
                item.put("app",id).put("service",row.getString("name"));
            }
        }
        return data;
    }
    void display(JSONArray data){
        rows=data;titles.clear();
        for(int i=0;i<rows.length();i++){
            JSONArray list=rows.optJSONObject(i).optJSONArray("cards");
            for(int j=0;j<list.length();j++)titles.add(list.optJSONObject(j));
        }
        startPage();
    }
    void notice(String message){Toast.makeText(this,message,Toast.LENGTH_LONG).show();}
    void receive(Intent intent){
        String payload=intent.getStringExtra("board");
        if(payload==null||payload.length()>80000)return;
        intent.removeExtra("board");
        try{
            String json=new String(Base64.decode(payload,Base64.URL_SAFE),StandardCharsets.UTF_8);
            JSONArray data=parse(json);
            new AlertDialog.Builder(this).setTitle("Actualizar Mi cartelera")
                .setMessage("¿Guardar "+data.length()+" filas enviadas desde Onn Control Center? Solo acepta si acabas de enviarlas.")
                .setNegativeButton("Cancelar",null).setPositiveButton("Guardar",(d,w)->{
                    display(data);getPreferences(0).edit().putString("rows",json).apply();
                }).show();
        }catch(Exception e){notice("No se pudieron leer las filas enviadas.");}
    }
    String defaultCatalog(){
        return "["
            +"{\"id\":\"app.netmirror.newtv\",\"name\":\"NetMirror TV · Películas en español\",\"cards\":["
                +"{\"title\":\"Oppenheimer\",\"url\":\"\",\"art\":\"https://i.ytimg.com/vi/uYPbbksJxIg/hqdefault.jpg\"},"
                +"{\"title\":\"Dune: Parte Dos\",\"url\":\"\",\"art\":\"https://i.ytimg.com/vi/Way9Dexny3w/hqdefault.jpg\"},"
                +"{\"title\":\"Interstellar\",\"url\":\"\",\"art\":\"https://i.ytimg.com/vi/zSWdZVtXT7E/hqdefault.jpg\"},"
                +"{\"title\":\"Inception\",\"url\":\"\",\"art\":\"https://i.ytimg.com/vi/YoHD9XEInc0/hqdefault.jpg\"},"
                +"{\"title\":\"El Club de la Pelea\",\"url\":\"\",\"art\":\"https://i.ytimg.com/vi/qtRKdVHc-cE/hqdefault.jpg\"}"
            +"]},"
            +"{\"id\":\"live.playerpro\",\"name\":\"TV en vivo · Player Pro (Perú)\",\"cards\":["
                +"{\"title\":\"América TV · En vivo\",\"url\":\"\",\"art\":\"\"},"
                +"{\"title\":\"Latina Televisión · En vivo\",\"url\":\"\",\"art\":\"\"},"
                +"{\"title\":\"ATV Perú · En vivo\",\"url\":\"\",\"art\":\"\"},"
                +"{\"title\":\"Panamericana TV · En vivo\",\"url\":\"\",\"art\":\"\"},"
                +"{\"title\":\"TV Perú · En vivo\",\"url\":\"\",\"art\":\"\"}"
            +"]},"
            +"{\"id\":\"tv.pluto.android\",\"name\":\"Pluto TV · Cine y TV en vivo\",\"cards\":["
                +"{\"title\":\"Pluto TV Cine Estelar\",\"url\":\"\",\"art\":\"\"},"
                +"{\"title\":\"Pluto TV Cine Acción\",\"url\":\"\",\"art\":\"\"},"
                +"{\"title\":\"Pluto TV Películas\",\"url\":\"\",\"art\":\"\"},"
                +"{\"title\":\"Pluto TV Noticias\",\"url\":\"\",\"art\":\"\"}"
            +"]},"
            +"{\"id\":\"com.android.mgstv\",\"name\":\"Xuper TV · Canales y Películas\",\"cards\":["
                +"{\"title\":\"Canales Peruanos en vivo\",\"url\":\"\",\"art\":\"\"},"
                +"{\"title\":\"Películas en vivo\",\"url\":\"\",\"art\":\"\"},"
                +"{\"title\":\"Deportes en vivo\",\"url\":\"\",\"art\":\"\"}"
            +"]},"
            +"{\"id\":\"org.smarttube.stable\",\"name\":\"SmartTube · Música y Recomendados\",\"cards\":["
                +"{\"title\":\"Mix Música Latina\",\"url\":\"https://www.youtube.com/watch?v=kJQP7kiw5Fk\",\"art\":\"https://i.ytimg.com/vi/kJQP7kiw5Fk/hqdefault.jpg\"},"
                +"{\"title\":\"Salsa Clásica en Vivo\",\"url\":\"https://www.youtube.com/watch?v=YXnjy5YlDwk\",\"art\":\"https://i.ytimg.com/vi/YXnjy5YlDwk/hqdefault.jpg\"},"
                +"{\"title\":\"Rock en Español\",\"url\":\"https://www.youtube.com/watch?v=fJ9rUzIMcZQ\",\"art\":\"https://i.ytimg.com/vi/fJ9rUzIMcZQ/hqdefault.jpg\"},"
                +"{\"title\":\"Lo-Fi Chill Beats\",\"url\":\"https://www.youtube.com/watch?v=jfKfPfyJRdk\",\"art\":\"https://i.ytimg.com/vi/jfKfPfyJRdk/hqdefault.jpg\"}"
            +"]}"
        +"]";
    }
    @Override public void onCreate(Bundle state){
        super.onCreate(state);
        DisplayMetrics metrics=getResources().getDisplayMetrics();
        unit=Math.min(metrics.widthPixels/960f,metrics.heightPixels/540f);
        history=getSharedPreferences("usage",MODE_PRIVATE);
        LinearLayout root=rootView=stack(true);
        root.setBackgroundColor(DARK);
        header(root);
        page=new ScrollView(this);page.setVerticalScrollBarEnabled(false);page.setFocusable(false);
        body=stack(true);body.setPadding(0,0,0,u(40));page.addView(body);root.addView(page,-1,-1);
        setContentView(root);
        try{
            String saved=getPreferences(0).getString("rows","[]");
            if(saved.equals("[]"))saved=defaultCatalog();
            display(parse(saved));
        }
        catch(JSONException e){display(new JSONArray());notice("Revisa las filas en Windows.");}
        receive(getIntent());
    }
    @Override protected void onNewIntent(Intent intent){
        super.onNewIntent(intent);
        if(detail!=null)detail.dismiss();
        startPage();receive(intent);
    }
    @Override public void onBackPressed(){
        if(secondary||!home.hasFocus()){startPage();return;}
        super.onBackPressed();
    }
    @Override public void onWindowFocusChanged(boolean focused){
        super.onWindowFocusChanged(focused);
        if(!focused)cancelPreview();
    }
    @Override protected void onPause(){cancelPreview();super.onPause();}
    @Override protected void onDestroy(){
        cancelPreview();
        if(detail!=null)detail.dismiss();
        pool.shutdownNow();super.onDestroy();
    }
}
