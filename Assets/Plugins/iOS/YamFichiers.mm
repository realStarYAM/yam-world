// Choix de fichiers et thème du système pour iOS et iPadOS.
#import <UIKit/UIKit.h>
#import <QuartzCore/QuartzCore.h>
#import <UniformTypeIdentifiers/UniformTypeIdentifiers.h>

extern UIViewController* UnityGetGLViewController();

static NSString* resultat = @"";

@interface YamChoix : NSObject <UIDocumentPickerDelegate>
@property(nonatomic, copy) NSString* dossier;
@end

@implementation YamChoix
- (void)documentPicker:(UIDocumentPickerViewController*)c didPickDocumentsAtURLs:(NSArray<NSURL*>*)urls
{
    NSURL* de = urls.firstObject;
    if (!de) { resultat = @"annule"; return; }
    NSString* vers = [self.dossier stringByAppendingPathComponent:de.lastPathComponent];
    BOOL acces = [de startAccessingSecurityScopedResource];
    NSError* erreur = nil;
    [NSFileManager.defaultManager removeItemAtPath:vers error:nil];
    BOOL ok = [NSFileManager.defaultManager copyItemAtURL:de toURL:[NSURL fileURLWithPath:vers] error:&erreur];
    if (acces) [de stopAccessingSecurityScopedResource];
    resultat = ok ? vers : @"erreur";
}
- (void)documentPickerWasCancelled:(UIDocumentPickerViewController*)c { resultat = @"annule"; }
@end

static YamChoix* choix;
static __weak UIDocumentPickerViewController* fenetre;
static CFTimeInterval fermee;
static bool vue;

extern "C"
{
    void YamChoisir(const char* dossier)
    {
        resultat = @"";
        choix = [YamChoix new];
        choix.dossier = [NSString stringWithUTF8String:dossier];
        UIDocumentPickerViewController* p = [[UIDocumentPickerViewController alloc] initForOpeningContentTypes:@[ UTTypeItem ] asCopy:YES];
        p.delegate = choix;
        fenetre = p;
        fermee = 0;
        vue = false;
        [UnityGetGLViewController() presentViewController:p animated:YES completion:nil];
    }

    // Vide tant que rien n'est choisi. Le texte reste valable jusqu'au choix suivant.
    // iPadOS peut fermer la fenêtre sans prévenir : après 2 secondes sans réponse, c'est une annulation.
    // L'ouverture peut être lente : on attend 15 secondes tant que la fenêtre n'a pas été vue.
    const char* YamResultat()
    {
        if (choix && resultat.length == 0)
        {
            CFTimeInterval t = CACurrentMediaTime();
            if (fenetre.presentingViewController) { vue = true; fermee = 0; }
            else if (fermee == 0) fermee = t;
            else if (t - fermee > (vue ? 2 : 15)) resultat = @"annule";
        }
        return resultat.UTF8String;
    }

    bool YamSombre() { return UITraitCollection.currentTraitCollection.userInterfaceStyle == UIUserInterfaceStyleDark; }
}
