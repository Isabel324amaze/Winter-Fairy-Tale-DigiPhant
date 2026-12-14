import unittest
from types import SimpleNamespace
from bridge import RideRoles, PerformerTracker, extract_features, requested_count, rhythm_hand_mask, giraffe_palms, shop_number, guide_gesture, wrist_owner, rider_hands, boss_pose_mask, BOSS_FIST, BOSS_PALM, BOSS_VEE, PeopleFinder, shoulder_line, SteadySigns, arm_signs, stage_signs, ArmSigns, SeatClaims


class RegistrationTests(unittest.TestCase):
    def setUp(self):
        self.roles = RideRoles()

    @staticmethod
    def player(x, wrist=0, y=.42, body_shift=0):
        body = x + body_shift
        joints = [SimpleNamespace(x=body, y=.5, visibility=1, presence=1) for _ in range(33)]
        joints[11].x, joints[12].x = body - .06, body + .06
        joints[15].x, joints[15].y = body + wrist, y
        return ((body, .5), [], [1] * 6, joints)

    def wave(self, who, role, request, start, order=(.5, .8, .2)):
        for frame, wrist in enumerate((-.02, .04, .11, .05, -.02, .04, .11)):
            poses = [self.player(x, wrist if x in who else 0) for x in order]
            shades = [(220 * x, 100, 100) for x in order]
            assigned = self.roles.enroll(poses, role, request, start + frame * .12, shades)
        return {key: order[index] for key, index in assigned.items()}

    def test_only_wave_binds_roles_and_reordered_detections_keep_slots(self):
        for frame in range(12):
            poses = [self.player(.5, .06, .25)]  # A raised hand held still.
            self.assertFalse(self.roles.enroll(poses, 1, 1, frame * .12))
        self.assertEqual(self.wave({.5, .8}, 1, 1, 2), {})
        self.assertEqual(self.wave({.5}, 1, 1, 4), {1: .5})
        self.assertEqual(self.wave({.5}, 2, 2, 5), {1: .5})
        self.assertEqual(self.wave({.8}, 2, 2, 6), {1: .5, 2: .8})
        expected = {1: .5, 2: .8, 3: .2}
        self.assertEqual(self.wave({.2}, 3, 3, 7), expected)
        self.assertEqual(self.wave(set(), 0, 3, 8, (.2, .8, .5)), expected)

    def test_small_single_wave_binds_but_one_way_motion_does_not(self):
        for frame, wrist in enumerate((0, .02, .047, .047, .023, 0, 0)):
            assigned = self.roles.enroll([self.player(.5, wrist)], 1, 1, frame * .15)
            if frame < 6:
                self.assertFalse(assigned)
        self.assertEqual(assigned, {1: 0})

    def test_swaying_or_raising_body_does_not_bind(self):
        for frame, shift in enumerate((0, .06, .12, .06, 0, .06, .12)):
            pose = self.player(.45, y=.45 - shift, body_shift=shift)
            self.assertFalse(self.roles.enroll([pose], 1, 1, frame * .12))

    def test_bystander_does_not_take_reserved_role_and_bound_player_can_return(self):
        self.wave({.5}, 1, 1, 0)
        self.wave({.8}, 2, 2, 1)
        self.wave({.2}, 3, 3, 2)
        same_position = [self.player(.49), self.player(.8)]
        bystander = [(230, 100, 100), (176, 100, 100)]
        original = [(110, 100, 100), (176, 100, 100)]
        self.assertEqual(self.roles.enroll(same_position, 0, 3, 3.1, bystander), {2: 1})
        self.assertEqual(set(self.roles.centers), {1, 2, 3})
        self.assertEqual(self.roles.enroll(same_position, 0, 3, 4.2, bystander), {2: 1})
        self.assertEqual(self.roles.enroll(same_position, 0, 3, 5.0, original), {1: 0, 2: 1})

    def test_wave_uses_typical_shirt_colour_instead_of_the_last_frame(self):
        for frame, wrist in enumerate((-.02, .04, .11, .05, -.02, .04, .11)):
            colour = (200, 100, 100) if frame == 5 else (80, 100, 100)
            self.roles.enroll([self.player(.5, wrist)], 1, 1, frame * .12, [colour])
        self.assertLess(sum(abs(actual - expected) for actual, expected in zip(self.roles.colours[1], (80, 100, 100))), .01)
        self.assertEqual(self.roles.enroll([self.player(.5)], 0, 1, 1.6, [(80, 100, 100)]), {1: 0})

    def test_crossing_distinct_shirts_keeps_player_roles(self):
        self.wave({.5}, 1, 1, 0)
        self.wave({.8}, 2, 2, 1)
        colours = [(110, 100, 100), (176, 100, 100)]
        for frame, (first, second) in enumerate(((.57, .74), (.63, .69), (.70, .62))):
            poses = [self.player(first), self.player(second)]
            self.assertEqual(self.roles.enroll(poses, 0, 2, 1.8 + frame * .1, colours),
                             {1: 0, 2: 1})

    def test_ambiguous_return_reserves_role_until_explicit_rebind(self):
        self.wave({.5}, 1, 1, 0)
        self.wave({.8}, 2, 2, 1)
        self.roles.colours[2] = self.roles.colours[1]
        self.assertEqual(self.roles.enroll([self.player(.5)], 0, 2, 4, [(110, 100, 100)]), {})
        self.assertEqual(self.wave({.5}, 1, 3, 5, (.5,)), {1: .5})
        self.assertIn(2, self.roles.centers)


class RhythmHandTests(unittest.TestCase):
    def hand(self, raised=(5, 9, 13, 17), thumb_out=False, direction=(0, -1),
             aspect=1, side=1, origin=(.5, .5), scale=.1):
        across, along = direction
        coords = {0: (0, 0), 4: (-1.22 if thumb_out else -.22, 1)}
        for i, x in zip((5, 9, 13, 17), (-.45, -.10, .2, .40)):
            coords.update({
                i: (x, 1), i + 1: (x, 1.4), i + 2: (x, 1.6),
                i + 3: (x, 1.9 if i in raised else 1.15),
            })
        points = [SimpleNamespace(x=origin[0], y=origin[1], z=0.) for _ in range(21)]
        for i, (x, y) in coords.items():
            px = origin[0] + scale * (across * y - along * x * side) / aspect
            py = origin[1] + scale * (along * y + across * x * side)
            points[i] = SimpleNamespace(x=px, y=py, z=0.)
        return points

    def test_guide_signs_are_independent_of_rhythm_and_numbers(self):
        for side in (-1, 1):
            for raised in ((), (5,), (5,9), (5,9,13), (5,9,13,17)):
                hand=self.hand(raised=raised, side=side)
                self.assertEqual(guide_gesture(hand,hand,1),0)
            ok=self.hand(raised=(9,13,17),side=side)
            ok[4]=SimpleNamespace(x=ok[8].x+.002*side,y=ok[8].y,z=ok[8].z)
            self.assertEqual(guide_gesture(ok,ok,1),1)
            thumb=self.hand(raised=(),side=side)
            thumb[2]=SimpleNamespace(x=.40,y=.39,z=0)
            thumb[3]=SimpleNamespace(x=.40,y=.33,z=0)
            thumb[4]=SimpleNamespace(x=.40,y=.27,z=0)
            self.assertEqual(guide_gesture(thumb,thumb,1),2)
            inverted=[SimpleNamespace(x=p.x,y=1-p.y,z=p.z) for p in thumb]
            self.assertEqual(guide_gesture(inverted,thumb,1),0)

    def test_shop_digits_on_either_hand(self):
        for side in (-1, 1):
            for direction in ((0, -1), (1, 0)):
                for raised, thumb, digit in (
                    ((5,), False, 1), ((5, 9), False, 2),
                    ((5, 9, 13), False, 3), ((9, 13, 17), False, 3),
                    ((5, 9), True, 3), ((5, 9, 13, 17), False, 4),
                    ((5, 9, 13, 17), True, 0), ((), False, 0), ((5, 17), True, 0),
                ):
                    hand = self.hand(raised=raised, thumb_out=thumb, side=side, direction=direction)
                    self.assertEqual(shop_number(hand), digit)
        self.assertEqual(shop_number([]), 0)

    def test_boss_battle_signs(self):
        for side in (-1, 1):
            def mask(raised, thumb=False):
                hand = self.hand(raised=raised, thumb_out=thumb, side=side)
                return boss_pose_mask([(None, hand, hand)])
            self.assertEqual(mask(()), BOSS_FIST)
            self.assertEqual(mask((5, 9, 13, 17)), BOSS_PALM)
            self.assertEqual(mask((5, 9)), BOSS_VEE)
            self.assertEqual(mask((5, 9), thumb=True), BOSS_VEE)
            self.assertEqual(mask((5,)), 0)
            self.assertEqual(boss_pose_mask([]), 0)
            fist = self.hand(raised=(), side=side)
            palm = self.hand(raised=(5, 9, 13, 17), side=side)
            self.assertEqual(boss_pose_mask([(None, fist, fist), (None, palm, palm)]), BOSS_FIST | BOSS_PALM)

    def test_stationary_palm_orientation_for_both_hands_and_all_directions(self):
        for aspect in (9 / 16, 1, 16 / 9):
            for side in (-1, 1):
                for direction, action in (
                    ((0, -1), 1), ((0, 1), 2), ((-1, 0), 3), ((1, 0), 4),
                ):
                    with self.subTest(aspect=aspect, side=side, action=action):
                        world = self.hand(side=side)
                        image = self.hand(direction=direction, aspect=aspect, side=side)
                        self.assertEqual(rhythm_hand_mask(image, world, aspect), ((1 << (action - 1)) if action != 2 else 0))
                        mirror_action = {3: 4, 4: 3}.get(action, action)
                        self.assertEqual(rhythm_hand_mask(image, world, aspect, True), ((1 << (mirror_action - 1)) if mirror_action != 2 else 0))

    def test_direction_ignores_screen_location_scale_and_angled_thumb(self):
        world = self.hand(thumb_out=True)
        for origin, scale in (((.3, .3), .04), ((.8, .65), .09)):
            image = self.hand(direction=(.28, -.96), raised=(5, 9, 13),
                              origin=origin, scale=scale, thumb_out=True)
            self.assertEqual(rhythm_hand_mask(image, world, 1), 1)

    def test_fist_and_partial_hands(self):
        for raised, thumb, action in (((), False, 16), ((5, 17), True, 0), ((5,), True, 0)):
            with self.subTest(raised=raised):
                hand = self.hand(raised=raised, thumb_out=thumb)
                self.assertEqual(rhythm_hand_mask(hand, hand, 1), action)

    def test_spread_fingers_only_match_open_in_every_direction(self):
        for side in (-1, 1):
            world = self.hand(thumb_out=True, side=side)
            for tip in (8, 12, 16, 20):
                world[tip].x = .5 + (world[tip].x-.5)*1.65
            for direction, bit in (((0, -1), 1), ((0, 1), 0), ((-1, 0), 4),
                                   ((1, 0), 8), ((.707, .707), 0)):
                image = self.hand(direction=direction, side=side)
                self.assertEqual(rhythm_hand_mask(image, world, 1), 32)

    def test_hand_ownership_resolves_close_players_without_guessing_a_tie(self):
        def observation(x):
            joints = [SimpleNamespace(x=x, y=.5, visibility=1, presence=1) for _ in range(33)]
            return ((x, .5), [], [], joints)

        poses = [observation(.30), observation(.33), observation(.75)]
        assignments = {1: 0, 2: 1, 3: 2}
        close = self.hand(origin=(.304, .5))
        middle = self.hand(origin=(.315, .5))
        right = self.hand(origin=(.75, .5))
        self.assertEqual(wrist_owner(close, poses, 1), (0, 15))
        self.assertIsNone(wrist_owner(middle, poses, 1))
        result = SimpleNamespace(hand_landmarks=[close, middle, right],
                                 hand_world_landmarks=[close, middle, right])
        self.assertEqual([len(rider_hands(result, poses, assignments, False, 1, p))
                          for p in (1, 2, 3)], [1, 0, 1])

    def test_hand_in_front_of_a_player_is_theirs_when_the_body_wrist_is_not_seen(self):
        def observation(x):
            joints = [SimpleNamespace(x=x, y=.5, visibility=1, presence=1) for _ in range(33)]
            joints[11].x, joints[12].x = x + .05, x - .05
            for wrist in (15, 16):
                joints[wrist].visibility = 0
            return ((x, .5), [], [], joints)

        poses = [observation(.25), observation(.50), observation(.75)]
        self.assertEqual(wrist_owner(self.hand(origin=(.53, .45)), poses, 16 / 9), (1, 15))
        self.assertEqual(wrist_owner(self.hand(origin=(.22, .60)), poses, 16 / 9), (0, 16))
        self.assertIsNone(wrist_owner(self.hand(origin=(.375, .5)), poses, 16 / 9))   # between two players
        self.assertIsNone(wrist_owner(self.hand(origin=(.50, .05)), poses, 16 / 9))    # far above the head
        result = SimpleNamespace(hand_landmarks=[self.hand(origin=(.74, .5))] * 2,
                                 hand_world_landmarks=[self.hand(origin=(.74, .5))] * 2)
        self.assertEqual([len(rider_hands(result, poses, {1: 1, 2: 2, 3: 0}, False, 16 / 9, p)) for p in (1, 2, 3)], [0, 2, 0])

    def test_giraffes_accept_either_palm_without_a_partner(self):
        left = self.hand(origin=(.25, .5), direction=(-1, 0))
        right = self.hand(origin=(.75, .5), direction=(1, 0))
        def observation(x, raised=False):
            joints = [SimpleNamespace(x=x, y=.5, visibility=1, presence=1) for _ in range(33)]
            if raised:
                joints[16].y = .3
            return ((x,.5), [], [], joints)
        poses = [observation(.75), observation(.25)]
        assigned = {2: 0, 3: 1}
        for hands, slots in (([], []), ([left], [3]), ([right], [2]), ([right,left], [2,3])):
            result = SimpleNamespace(hand_landmarks=hands, hand_world_landmarks=hands)
            palms = giraffe_palms(result, poses, assigned, 1)
            self.assertEqual([p['slot'] for p in palms], slots)
            for p in palms:
                self.assertGreater(p['x'] if p['slot'] == 2 else -p['x'], .98)
        self.assertEqual(giraffe_palms(SimpleNamespace(hand_landmarks=[left],
                         hand_world_landmarks=[self.hand(raised=())]), poses, assigned, 1), [])

    def test_diagonal_and_foreshortened_palm_do_not_guess(self):
        world = self.hand()
        for image in (self.hand(direction=(.707, -.707)), self.hand(scale=.002)):
            self.assertEqual(rhythm_hand_mask(image, world, 1), 0)


class TrackingTests(unittest.TestCase):
    def test_automatic_three_riders_and_missing_players(self):
        def observations(*xs):
            return [((x,.5), [], [], []) for x in xs]
        roles=RideRoles()
        self.assertEqual(roles.auto_trio(observations(.5),True),{1:0})
        self.assertEqual(roles.auto_trio(observations(.82,.48,.19),True),{1:1,2:2,3:0})
        self.assertEqual(roles.auto_trio(observations(.18,.80),True),{2:0,3:1})
        self.assertEqual(roles.auto_trio(observations(.51,.80,.20),True),{1:0,2:2,3:1})
        self.assertEqual(RideRoles().auto_trio(observations(.61,.46,.53),False),{3:1,1:2,2:0})

    def test_riders_sitting_close_together_all_get_roles_as_they_appear(self):
        def observations(*xs):
            return [((x,.5), [], [], []) for x in xs]
        roles=RideRoles()
        self.assertEqual(roles.auto_trio(observations(.50),False),{1:0})
        self.assertEqual(roles.auto_trio(observations(.50,.655),False),{1:0,2:1})
        self.assertEqual(roles.auto_trio(observations(.345,.50,.655),False),{3:0,1:1,2:2})
        self.assertEqual(roles.auto_trio(observations(.655,.345,.50),False),{3:1,1:2,2:0})
        # Two arrive first and the guess is provisional; the third body corrects it.
        roles=RideRoles()
        roles.auto_trio(observations(.40,.60),False)
        self.assertEqual(roles.auto_trio(observations(.40,.60,.80),False),{3:0,1:1,2:2})

    def test_seats_stay_fixed_once_three_riders_have_settled(self):
        def observations(*xs):
            return [((x,.5), [], [], []) for x in xs]
        roles=RideRoles()
        for _ in range(12):
            self.assertEqual(roles.auto_trio(observations(.35,.50,.65),False),{3:0,1:1,2:2})
        self.assertTrue(roles.seats_fixed)
        # The elephant steps away: nobody shuffles up, and the seat is theirs when they return.
        for _ in range(5):
            self.assertEqual(roles.auto_trio(observations(.35,.65),False),{3:0,2:1})
        self.assertEqual(roles.auto_trio(observations(.65,.52,.35),False),{2:0,1:1,3:2})
        # Everyone lost for a moment, then seen again in any order: same seats, same roles.
        self.assertEqual(roles.auto_trio(observations(),False),{})
        self.assertEqual(roles.auto_trio(observations(.51,.34,.66),False),{1:0,3:1,2:2})
        # Riders lean but keep their seats.
        for step in range(1,8):
            lean=.01*step
            self.assertEqual(roles.auto_trio(observations(.34+lean,.51+lean,.66+lean),False),{3:0,1:1,2:2})
        # A passer-by on the far left does not take a seat while its rider is still in it.
        self.assertEqual(roles.auto_trio(observations(.10,.41,.58,.73),False),{3:1,1:2,2:3})

    def test_roles_survive_detection_reordering_and_dropout(self):
        t = PerformerTracker(3)
        self.assertEqual(t.assign([(.8, .5), (.2, .5)]), {})
        self.assertEqual(t.assign([(.8, .5), (.2, .5), (.5, .5)]), {1: 1, 2: 2, 3: 0})
        self.assertEqual(t.assign([(.51, .5), (.81, .5), (.21, .5)]), {1: 2, 2: 0, 3: 1})
        self.assertEqual(t.assign([(.52, .5), (.22, .5)]), {1: 1, 2: 0})
        self.assertEqual(t.assign([(.82, .5)]), {3: 0})

    def test_ambiguous_assignment_is_rejected(self):
        t = PerformerTracker(3)
        t.assign([(.2, .5), (.4, .5), (.8, .5)])
        # The body at .3 could be P1 or P2, so only those two pause; P3 at .8 keeps playing (Diva's rule).
        self.assertEqual(t.assign([(.3, .5), (.8, .5)]), {3: 1})
        t.reset()
        self.assertIsNone(t.positions)

    def test_one_and_two_people_with_extra_bystanders(self):
        for count in (1, 2):
            t = PerformerTracker(count)
            assigned = t.assign([(.8, .5), (.2, .5), (.5, .5)])
            self.assertEqual(len(assigned), count)
            self.assertEqual(assigned[1], 1)
            self.assertEqual(t.assign([(.21, .5)]), {1: 0})

    def test_count_request_validation(self):
        for count in (1, 2, 3):
            self.assertEqual(requested_count('{"version":1,"performerCount":%d}' % count), count)
        for data in ('null', '[]', 'bad', '{"version":1,"performerCount":0}',
                     '{"version":1,"performerCount":4}', '{"version":1,"performerCount":5}', '{"version":1,"performerCount":true}',
                     '{"version":1,"performerCount":"2"}', '{"version":2,"performerCount":2}'):
            self.assertIsNone(requested_count(data))

    def test_fourth_detection_does_not_create_a_player(self):
        with self.assertRaises(ValueError):
            PerformerTracker(4)
        tracker = PerformerTracker(3)
        self.assertEqual(len(tracker.assign([(.1, .5), (.35, .5), (.6, .5), (.85, .5)])), 3)

    def test_upper_body_works_with_no_visible_lower_body(self):
        points = [SimpleNamespace(x=.5, y=.5, presence=0., visibility=0.) for _ in range(33)]
        for i, xy in {11:(.4,.3), 12:(.6,.3), 15:(.3,.5), 16:(.7,.5)}.items():
            points[i] = SimpleNamespace(x=xy[0], y=xy[1], presence=1., visibility=1.)
        center, baseline, confidence = extract_features(points, True)
        self.assertEqual(center, (.5, .3))
        self.assertEqual(confidence, [1.] * 6)
        self.assertEqual(extract_features(points)[2][4], 0.)
        points[15].y -= .1
        _, raised, _ = extract_features(points, True)
        self.assertGreater(raised[0], baseline[0])
        self.assertEqual(raised[0], raised[2])
        self.assertEqual(raised[1], raised[3])
        points[11].y -= .05
        self.assertLess(extract_features(points, True)[1][4], baseline[4])
        points[15].visibility = 0.
        _, _, confidence = extract_features(points, True)
        self.assertEqual(confidence, [0., 1., 0., 1., 1., 0.])

    def test_features_are_translation_and_scale_invariant(self):
        points = [SimpleNamespace(x=.5, y=.5, presence=1., visibility=1.) for _ in range(33)]
        for i, xy in {11:(.4,.3),12:(.6,.3),23:(.4,.6),24:(.6,.6),15:(.2,.1),16:(.8,.2),27:(.4,.9),28:(.6,.9)}.items():
            points[i].x, points[i].y = xy
        _, first, _ = extract_features(points)
        for p in points:
            p.x = p.x * .5 + .1
            p.y = p.y * .5 + .2
        _, second, _ = extract_features(points)
        for a, b in zip(first, second):
            self.assertAlmostEqual(a, b)
        points[15].visibility = .1
        _, _, confidence = extract_features(points)
        self.assertEqual(confidence[0], .1)
        self.assertEqual(confidence[1], 1.)


class SteadySignTests(unittest.TestCase):
    def feed(self, signs, method, values, key='k', step=.033, start=0.):
        return [getattr(signs, method)(key, value, start + i * step) for i, value in enumerate(values)]

    def test_one_missed_frame_does_not_drop_a_held_sign_and_one_stray_frame_does_not_fake_it(self):
        self.assertEqual(self.feed(SteadySigns(), 'bits', [1, 1, 0, 1, 1]), [0, 1, 1, 1, 1])
        self.assertEqual(self.feed(SteadySigns(), 'bits', [0, 0, 1, 0, 0, 0]), [0] * 6)

    def test_bits_are_independent_and_a_released_sign_ends_within_three_frames(self):
        self.assertEqual(self.feed(SteadySigns(), 'bits', [5, 5, 4, 4, 4, 0, 0, 0]), [0, 5, 5, 5, 4, 4, 4, 0])

    def test_shelf_number_follows_the_number_shown_most_and_then_latest(self):
        self.assertEqual(self.feed(SteadySigns(), 'choice', [2, 2, 0, 2, 3, 3, 3]), [0, 2, 2, 2, 2, 3, 3])

    def test_old_frames_are_forgotten_after_a_pause(self):
        signs = SteadySigns()
        self.feed(signs, 'bits', [1, 1])
        self.assertEqual(signs.bits('k', 1, 5.), 0)

    def test_a_loose_ok_ring_and_half_straight_counting_fingers_are_accepted(self):
        loose = RhythmHandTests().hand(raised=(9, 13, 17))
        loose[4].x, loose[4].y, loose[4].z = loose[8].x + .38 * .1, loose[8].y, loose[8].z   # tips .38 palm apart
        self.assertEqual(guide_gesture(loose, loose, 1), 1)


class ArmSignTests(unittest.TestCase):
    """A player seen by a 16:9 camera: shoulders .10 of the frame wide, at mid height."""
    ASPECT = 16 / 9

    def pose(self, x=.5, left=None, right=None, head=0., tilt=0., width=.10):
        """left / right: how far that wrist is above the shoulder line, in shoulder widths (None = out of view).
        head: nose offset toward the player's own left, in shoulder widths. tilt: left shoulder lower by this much."""
        joints = [SimpleNamespace(x=x, y=.5, z=0, visibility=1, presence=1) for _ in range(33)]
        up = width * self.ASPECT                                  # one shoulder width, as a share of frame height
        joints[11].x, joints[12].x = x + width / 2, x - width / 2  # the player's left is on the camera's right
        joints[11].y, joints[12].y = .5 + tilt * up / 2, .5 - tilt * up / 2
        joints[0].x, joints[0].y = x + head * width, .5 - .6 * up
        for wrist, rise, side in ((15, left, 1), (16, right, -1)):
            if rise is None:
                joints[wrist].visibility = 0
            else:
                joints[wrist].x, joints[wrist].y = x + side * .7 * width, .5 - rise * up
        return joints

    def read(self, **kwargs):
        return arm_signs(self.pose(**kwargs), self.ASPECT)

    def test_left_right_and_both_arms_at_any_distance_and_place(self):
        for width in (.05, .10, .22):
            for x in (.2, .5, .8):
                self.assertEqual(self.read(x=x, width=width, left=1.2, right=-1.5).arms, 1)
                self.assertEqual(self.read(x=x, width=width, left=-1.5, right=1.2).arms, 2)
                self.assertEqual(self.read(x=x, width=width, left=.9, right=1.4).arms, 3)
                self.assertEqual(self.read(x=x, width=width, left=-1.5, right=-1.5).arms, 0)

    def test_a_hand_at_chest_height_or_out_of_view_is_not_a_raised_arm(self):
        self.assertEqual(self.read(left=.2, right=-.3).arms, 0)
        self.assertEqual(self.read(left=None, right=None).arms, 0)
        self.assertFalse(self.read(left=None, right=None).visible)
        self.assertTrue(self.read(left=-1.5, right=None).visible)

    def test_lean_follows_the_head_and_ignores_the_shrug_of_a_raised_arm(self):
        self.assertEqual(self.read(left=-1.5, right=-1.5, head=.4, tilt=.2).lean, 1)
        self.assertEqual(self.read(left=-1.5, right=-1.5, head=-.4, tilt=-.2).lean, -1)
        self.assertEqual(self.read(left=-1.5, right=-1.5, head=.1).lean, 0)
        slight, deep = self.read(left=-1.5, right=-1.5, head=.30), self.read(left=-1.5, right=-1.5, head=.60)
        self.assertAlmostEqual(slight.amount, .5, delta=.06)
        self.assertEqual(deep.amount, 1.)
        self.assertEqual(self.read(left=-1.5, right=-1.5).amount, 0.)
        # Raising the left arm lifts the left shoulder; the head stays over the body.
        self.assertEqual(self.read(left=1.2, right=-1.5, tilt=-.3).lean, 0)

    def test_each_stage_reads_the_same_moves(self):
        self.assertEqual([ArmSigns(left=l, right=r, lean=n).shelf for l, r, n in
                          ((True, False, 0), (False, True, 0), (True, True, 0), (False, False, -1), (False, False, 1), (True, False, -1))],
                         [1, 2, 3, 4, 0, 1])
        self.assertEqual([ArmSigns(left=l, right=r).rhythm for l, r in ((True, False), (False, True), (True, True), (False, False))], [4, 8, 1, 0])
        self.assertEqual([ArmSigns(left=l, right=r).battle for l, r in ((True, False), (False, True), (True, True), (False, False))], [1, 2, 4, 0])

    def signs(self, stages, arms, mirrored=True, frames=3):
        steady = SteadySigns()
        for frame in range(frames):
            fields = stage_signs(stages, None, arms, [], {role: 0 for role in arms}, self.ASPECT, mirrored, False, steady, frame * .033)
        return fields

    def test_stages_work_without_the_hand_model(self):
        arms = {1: ArmSigns(True, left=True), 2: ArmSigns(True, lean=-1), 3: ArmSigns(True, left=True, right=True)}
        guide = self.signs((True, False, False, False, False), arms)
        self.assertEqual((guide['okRoles'], guide['gestureHandsVisible']), (0b101, 0b111))
        ride = self.signs((False, True, False, False, True), arms)
        self.assertEqual((ride['rhythmMask'], ride['rhythmHandVisible']), (4, True))
        # P2 leans to their own right: toward the right edge of the mirrored preview.
        self.assertEqual(ride['giraffePalms'], [dict(slot=2, x=1., y=0.)])
        self.assertEqual(self.signs((False, True, False, False, False), arms, mirrored=False)['giraffePalms'], [dict(slot=2, x=-1., y=0.)])
        shop = self.signs((False, False, False, True, False), arms)
        self.assertEqual(shop['shelfDigits'], [1, 4, 3])
        boss = self.signs((False, False, True, False, False), arms)
        self.assertEqual((boss['bossPoses'], boss['bossFists'], boss['bossVisible']), (1 | (4 << 6), 0b101, 0b111))

    def test_one_stray_frame_is_not_a_move(self):
        steady = SteadySigns()
        seen = []
        for frame, up in enumerate((False, True, False, False, False)):
            arms = {1: ArmSigns(True, left=up)}
            seen.append(stage_signs((True, False, False, True, False), None, arms, [], {1: 0}, self.ASPECT, True, False, steady, frame * .033))
        self.assertEqual([f['okRoles'] for f in seen], [0] * 5)
        self.assertEqual([f['shelfDigits'][0] for f in seen], [0] * 5)


class SeatClaimTests(unittest.TestCase):
    """Camera coordinates with a mirrored preview: x .8 is the preview's left third (P3), .5 the middle (P1), .2 the right (P2)."""
    UP, DOWN = ArmSigns(True, left=True, right=True), ArmSigns(True)

    def run_for(self, seats, people, seconds, start=0., step=.05):
        """people: list of (x, arms). Returns the last frame's roles as {role: x}."""
        roles = {}
        for k in range(round(seconds / step)):
            observations = [((x, .5), [], [], []) for x, _ in people]
            assigned = seats.update(observations, [a for _, a in people], True, start + k * step)
            roles = {role: people[i][0] for role, i in assigned.items()}
        return roles

    def test_one_player_holding_both_arms_locks_their_seat_without_the_others(self):
        seats = SeatClaims()
        self.assertEqual(self.run_for(seats, [(.5, self.UP), (.2, self.DOWN)], .6), {})
        self.assertAlmostEqual(seats.progress[0], .55, delta=.06)
        self.assertEqual(self.run_for(seats, [(.5, self.UP), (.2, self.DOWN)], .5, start=.6), {1: .5})
        self.assertEqual(seats.progress, [1., 0., 0.])
        self.assertEqual(self.run_for(seats, [(.5, self.DOWN), (.8, self.UP)], 1.1, start=2), {1: .5, 3: .8})

    def test_a_short_dropout_does_not_restart_the_hold_but_lowering_the_arms_does(self):
        seats = SeatClaims()
        self.run_for(seats, [(.2, self.UP)], .6)
        self.run_for(seats, [], .2, start=.6)                     # lost for 0.2 s
        self.assertEqual(self.run_for(seats, [(.2, self.UP)], .3, start=.8), {2: .2})
        other = SeatClaims()
        self.run_for(other, [(.2, self.UP)], .6)
        self.run_for(other, [(.2, self.DOWN)], .5, start=.6)
        self.assertEqual(self.run_for(other, [(.2, self.UP)], .5, start=1.1), {})

    def test_three_standing_still_lock_by_themselves(self):
        seats = SeatClaims()
        trio = [(.8, self.DOWN), (.5, self.DOWN), (.2, self.DOWN)]
        self.assertEqual(self.run_for(seats, trio, 2.5), {})
        self.assertEqual(self.run_for(seats, trio, .6, start=2.5), {3: .8, 1: .5, 2: .2})

    def test_three_standing_close_together_in_the_middle_still_get_three_seats(self):
        seats = SeatClaims()
        huddle = [(.58, self.DOWN), (.50, self.DOWN), (.42, self.DOWN)]   # all inside the middle third
        self.assertEqual(self.run_for(seats, huddle, 3.2), {3: .58, 1: .50, 2: .42})
        # Or one of them holds both arms up first: that seat locks in a second, the others still by order.
        other = SeatClaims()
        self.assertEqual(self.run_for(other, [(.58, self.UP), (.50, self.DOWN), (.42, self.DOWN)], 1.1), {3: .58})

    def test_locked_roles_stay_with_their_seats(self):
        seats = SeatClaims()
        self.run_for(seats, [(.8, self.DOWN), (.5, self.DOWN), (.2, self.DOWN)], 3.2)
        # Everyone leans and drifts a little: same roles.
        self.assertEqual(self.run_for(seats, [(.75, self.UP), (.55, self.DOWN), (.25, self.DOWN)], .5, start=4),
                         {3: .75, 1: .55, 2: .25})
        # The right giraffe (home .2) steps out. Someone at the far edge of that seat, away from the home spot,
        # only gets the role after a second; nobody in the middle seat ever does.
        self.assertEqual(self.run_for(seats, [(.75, self.DOWN), (.55, self.DOWN)], .5, start=5), {3: .75, 1: .55})
        self.assertEqual(self.run_for(seats, [(.75, self.DOWN), (.55, self.DOWN), (.02, self.DOWN)], .3, start=5.5),
                         {3: .75, 1: .55})
        self.assertEqual(self.run_for(seats, [(.75, self.DOWN), (.55, self.DOWN), (.02, self.DOWN)], .8, start=5.8),
                         {3: .75, 1: .55, 2: .02})
        # Back on their own spot, the giraffe wins the role back at once from the stand-in.
        self.assertEqual(self.run_for(seats, [(.75, self.DOWN), (.55, self.DOWN), (.20, self.DOWN), (.02, self.DOWN)],
                                      .1, start=7), {3: .75, 1: .55, 2: .20})
        # Someone in the middle seat near the elephant's spot gets that role at once when it is free.
        self.assertEqual(self.run_for(seats, [(.75, self.DOWN), (.42, self.DOWN), (.20, self.DOWN)], .1, start=9),
                         {3: .75, 1: .42, 2: .20})

    def test_nobody_takes_a_role_from_another_seat(self):
        seats = SeatClaims()
        self.run_for(seats, [(.2, self.UP)], 1.1)
        self.assertEqual(self.run_for(seats, [(.5, self.DOWN)], 3, start=2), {})


class PeopleFinderTests(unittest.TestCase):
    """A stand-in camera: each person is one marked pixel column; detectors see only their slice."""
    COLUMNS = 1000

    def frame(self, people):
        import numpy as np
        picture = np.zeros((562, self.COLUMNS, 3), np.uint8)     # a 16:9 frame
        for x, width, *drop in people:
            # third value: how far the nose sits above the shoulders, in frame heights
            picture[0, round(x * self.COLUMNS)] = (1, round(width * self.COLUMNS), round((drop[0] if drop else 0) * 1000))
        return picture

    def detector(self, limit):
        def detect(view, timestamp=None):
            span = view.shape[1]
            found = []
            for column in range(span):
                marked, width, drop = (int(value) for value in view[0, column])
                if marked == 1:
                    joints = [SimpleNamespace(x=column / span, y=.5, z=0, visibility=1, presence=1) for _ in range(33)]
                    joints[0].y = .5 - drop / 1000
                    joints[11].x, joints[12].x = (column - width / 2) / span, (column + width / 2) / span
                    found.append((abs(column - span / 2), joints))
            found.sort(key=lambda item: item[0])
            return [joints for _, joints in found[:limit]]
        return detect

    def finder(self, wanted=3):
        return PeopleFinder([self.detector(1) for _ in range(3)], self.detector(2), wanted)

    def run_frames(self, finder, people, start, frames=20):
        for frame in range(frames):
            poses = finder.update(self.frame(people), start + frame * 50)
        return [round(shoulder_line(pose)[0], 2) for pose in poses]

    def test_three_close_players_off_centre_are_all_followed_in_frame_coordinates(self):
        people = [(.22, .08), (.33, .08), (.44, .08)]
        self.assertEqual(self.run_frames(self.finder(), people, 0), [.22, .33, .44])

    def test_a_missing_player_is_not_replaced_by_a_neighbour_and_can_return(self):
        finder = self.finder()
        trio = [(.25, .10), (.50, .10), (.75, .10)]
        self.assertEqual(self.run_frames(finder, trio, 0), [.25, .50, .75])
        self.assertEqual(self.run_frames(finder, [trio[0], trio[2]], 1000, frames=3), [.25, .75])
        self.assertEqual(self.run_frames(finder, [trio[0], trio[2]], 1150, frames=40), [.25, .75])
        self.assertEqual(len(finder.people), 2)
        self.assertEqual(self.run_frames(finder, trio, 3150), [.25, .50, .75])

    def test_players_who_shift_sideways_stay_followed(self):
        finder = self.finder()
        self.run_frames(finder, [(.25, .10), (.50, .10), (.75, .10)], 0)
        for step in range(1, 11):
            seen = self.run_frames(finder, [(.25 + .01 * step, .10), (.50 + .01 * step, .10), (.75 + .01 * step, .10)],
                                   1000 + step * 50, frames=1)
            self.assertEqual(len(seen), 3)

    def test_a_player_who_turns_sideways_is_not_mistaken_for_the_background(self):
        finder = self.finder()
        facing = [(.25, .10, .11), (.50, .10, .11), (.75, .10, .11)]
        self.assertEqual(self.run_frames(finder, facing, 0), [.25, .50, .75])
        turned = [facing[0], (.50, .03, .11), facing[2]]          # shoulders narrow, head and neck the same
        self.assertEqual(self.run_frames(finder, turned, 1000, frames=60), [.25, .50, .75])

    def test_background_sized_bodies_and_extra_people_are_ignored(self):
        finder = self.finder()
        self.assertEqual(self.run_frames(finder, [(.30, .12), (.60, .12), (.45, .04)], 0, frames=30), [.30, .60])
        solo = self.finder(wanted=1)
        self.assertEqual(self.run_frames(solo, [(.50, .24), (.85, .05)], 0), [.50])


if __name__ == '__main__':
    unittest.main()
