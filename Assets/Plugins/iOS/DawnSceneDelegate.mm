#import <UIKit/UIKit.h>
#import "UnityAppController.h"

// Unity 6000.0.60 creates its window in the application launch callback.
// UIKit's scene lifecycle supplies the window scene after that callback.
@interface DawnAppController : UnityAppController
@property(nonatomic, weak) UIWindowScene *gameScene;
@property(nonatomic, copy) NSDictionary *launchOptions;
- (void)connectGameScene:(UIWindowScene *)scene;
@end

@interface DawnSceneDelegate : UIResponder <UIWindowSceneDelegate>
@property(nonatomic, strong) UIWindow *window;
@end

@implementation DawnAppController
- (BOOL)application:(UIApplication *)application didFinishLaunchingWithOptions:(NSDictionary *)options {
    self.launchOptions = options;
    return YES;
}
- (UIWindowScene *)pickStartupWindowScene:(NSSet<UIScene *> *)scenes {
    return self.gameScene;
}
- (void)connectGameScene:(UIWindowScene *)scene {
    self.gameScene = scene;
    if (self.window) {
        self.window.windowScene = scene;
    } else {
        [super application:UIApplication.sharedApplication didFinishLaunchingWithOptions:self.launchOptions];
    }
    self.launchOptions = nil;
}
@end
IMPL_APP_CONTROLLER_SUBCLASS(DawnAppController)

@implementation DawnSceneDelegate
- (void)scene:(UIScene *)scene willConnectToSession:(UISceneSession *)session options:(UISceneConnectionOptions *)options {
    DawnAppController *controller = (DawnAppController *)GetAppController();
    [controller connectGameScene:(UIWindowScene *)scene];
    self.window = controller.window;
}
- (void)sceneWillEnterForeground:(UIScene *)scene {
    [GetAppController() applicationWillEnterForeground:UIApplication.sharedApplication];
}
- (void)sceneDidBecomeActive:(UIScene *)scene {
    [GetAppController() applicationDidBecomeActive:UIApplication.sharedApplication];
    self.window = GetAppController().window;
}
- (void)sceneWillResignActive:(UIScene *)scene {
    [GetAppController() applicationWillResignActive:UIApplication.sharedApplication];
}
- (void)sceneDidEnterBackground:(UIScene *)scene {
    [GetAppController() applicationDidEnterBackground:UIApplication.sharedApplication];
}
@end
