package com.fbsdktest.applinksender;

import android.app.Activity;
import android.content.Intent;
import android.net.Uri;
import android.os.Bundle;
import android.util.Log;

/**
 * Test helper: opens an App Link the way the Facebook app / App Links protocol does on Android,
 * i.e. ACTION_VIEW on the URL plus an "al_applink_data" Bundle extra (target_url, extras, referer_data, referer_app_link).
 * adb shell am start -n com.fbsdktest.applinksender/.SendActivity --es url ... --es target_url ... --es fb_ref ... --es promo ... --es pkg ...
 */
public class SendActivity extends Activity {
  @Override protected void onCreate(Bundle b) {
    super.onCreate(b);
    Intent in = getIntent();
    String url = in.getStringExtra("url");
    Intent link = new Intent(Intent.ACTION_VIEW, Uri.parse(url));
    link.addCategory(Intent.CATEGORY_BROWSABLE);
    String pkg = in.getStringExtra("pkg");
    if (pkg != null) link.setPackage(pkg);
    if (!"0".equals(in.getStringExtra("with_al"))) {
      Bundle al = new Bundle();
      al.putString("target_url", in.getStringExtra("target_url"));
      al.putString("version", "1.0");
      al.putString("user_agent", "FBTest AppLink Sender");
      Bundle extras = new Bundle();
      extras.putString("promo", in.getStringExtra("promo"));
      al.putBundle("extras", extras);
      Bundle refererData = new Bundle();
      refererData.putString("fb_ref", in.getStringExtra("fb_ref"));
      al.putBundle("referer_data", refererData);
      Bundle refererApp = new Bundle();
      refererApp.putString("url", "fb://feed");
      refererApp.putString("app_name", "Facebook");
      refererApp.putString("package", "com.facebook.katana");
      al.putBundle("referer_app_link", refererApp);
      link.putExtra("al_applink_data", al);
    }
    link.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK);
    Log.i("FBTestAppLinkSender", "sending " + link + " al=" + link.getBundleExtra("al_applink_data"));
    startActivity(link);
    finish();
  }
}
