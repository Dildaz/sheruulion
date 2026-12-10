#import <UIKit/UIKit.h>

@interface SheruSceneDelegate : UIResponder <UIWindowSceneDelegate>
@property (nonatomic, strong) UIWindow *window;
@end

@implementation SheruSceneDelegate

- (void)scene:(UIScene *)scene
willConnectToSession:(UISceneSession *)session
      options:(UISceneConnectionOptions *)connectionOptions API_AVAILABLE(ios(13.0)) {
    if (![scene isKindOfClass:[UIWindowScene class]]) return;
    UIWindowScene *windowScene = (UIWindowScene *)scene;

    id<UIApplicationDelegate> appDelegate = UIApplication.sharedApplication.delegate;
    UIWindow *unityWindow = nil;
    if ([appDelegate respondsToSelector:@selector(window)]) {
        unityWindow = [appDelegate window];
    }

    if (unityWindow == nil) {
        unityWindow = [[UIWindow alloc] initWithWindowScene:windowScene];
    } else if (unityWindow.windowScene != windowScene) {
        unityWindow.windowScene = windowScene;
    }

    self.window = unityWindow;
    [unityWindow makeKeyAndVisible];
}

- (void)sceneDidBecomeActive:(UIScene *)scene API_AVAILABLE(ios(13.0)) {
    id<UIApplicationDelegate> appDelegate = UIApplication.sharedApplication.delegate;
    if ([appDelegate respondsToSelector:@selector(applicationDidBecomeActive:)]) {
        [appDelegate applicationDidBecomeActive:UIApplication.sharedApplication];
    }
}

- (void)sceneWillResignActive:(UIScene *)scene API_AVAILABLE(ios(13.0)) {
    id<UIApplicationDelegate> appDelegate = UIApplication.sharedApplication.delegate;
    if ([appDelegate respondsToSelector:@selector(applicationWillResignActive:)]) {
        [appDelegate applicationWillResignActive:UIApplication.sharedApplication];
    }
}

- (void)sceneWillEnterForeground:(UIScene *)scene API_AVAILABLE(ios(13.0)) {
    id<UIApplicationDelegate> appDelegate = UIApplication.sharedApplication.delegate;
    if ([appDelegate respondsToSelector:@selector(applicationWillEnterForeground:)]) {
        [appDelegate applicationWillEnterForeground:UIApplication.sharedApplication];
    }
}

- (void)sceneDidEnterBackground:(UIScene *)scene API_AVAILABLE(ios(13.0)) {
    id<UIApplicationDelegate> appDelegate = UIApplication.sharedApplication.delegate;
    if ([appDelegate respondsToSelector:@selector(applicationDidEnterBackground:)]) {
        [appDelegate applicationDidEnterBackground:UIApplication.sharedApplication];
    }
}

@end

@interface UnityAppController : UIResponder <UIApplicationDelegate>
@end

@implementation UnityAppController (SheruSceneLifecycle)

- (UISceneConfiguration *)application:(UIApplication *)application
configurationForConnectingSceneSession:(UISceneSession *)connectingSceneSession
                               options:(UISceneConnectionOptions *)options API_AVAILABLE(ios(13.0)) {
    UISceneConfiguration *config = [[UISceneConfiguration alloc] initWithName:@"Default Configuration"
                                                                 sessionRole:connectingSceneSession.role];
    config.delegateClass = [SheruSceneDelegate class];
    return config;
}

@end
