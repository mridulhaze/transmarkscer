/*
Navicat MySQL Data Transfer

Source Server         : Picture_Mysql
Source Server Version : 50505
Source Host           : localhost:3306
Source Database       : mcq_solving

Target Server Type    : MYSQL
Target Server Version : 50505
File Encoding         : 65001

Date: 2026-12-17 15:37:32
*/

SET FOREIGN_KEY_CHECKS=0;

-- ----------------------------
-- Table structure for htemp_mcq_format
-- ----------------------------
DROP TABLE IF EXISTS `htemp_mcq_format`;
CREATE TABLE `htemp_mcq_format` (
  `sl` varchar(5) COLLATE latin1_general_ci DEFAULT NULL,
  `filename` varchar(255) COLLATE latin1_general_ci DEFAULT NULL,
  `col_code` varchar(255) COLLATE latin1_general_ci DEFAULT NULL,
  `reg_no` varchar(255) COLLATE latin1_general_ci DEFAULT NULL,
  `year` varchar(255) COLLATE latin1_general_ci DEFAULT NULL,
  `semester` varchar(255) COLLATE latin1_general_ci DEFAULT NULL,
  `exm_year` varchar(255) COLLATE latin1_general_ci DEFAULT NULL,
  `course_code` varchar(255) COLLATE latin1_general_ci DEFAULT NULL,
  `mca1` varchar(255) COLLATE latin1_general_ci DEFAULT NULL,
  `mca2` varchar(255) COLLATE latin1_general_ci DEFAULT NULL,
  `mca3` varchar(255) COLLATE latin1_general_ci DEFAULT NULL,
  `mca4` varchar(255) COLLATE latin1_general_ci DEFAULT NULL,
  `mca5` varchar(255) COLLATE latin1_general_ci DEFAULT NULL,
  `mca6` varchar(255) COLLATE latin1_general_ci DEFAULT NULL,
  `mca7` varchar(255) COLLATE latin1_general_ci DEFAULT NULL,
  `mca8` varchar(255) COLLATE latin1_general_ci DEFAULT NULL,
  `mca9` varchar(255) COLLATE latin1_general_ci DEFAULT NULL,
  `mca10` varchar(255) COLLATE latin1_general_ci DEFAULT NULL,
  `mca11` varchar(255) COLLATE latin1_general_ci DEFAULT NULL,
  `mca12` varchar(255) COLLATE latin1_general_ci DEFAULT NULL,
  `mca13` varchar(255) COLLATE latin1_general_ci DEFAULT NULL,
  `mca14` varchar(255) COLLATE latin1_general_ci DEFAULT NULL,
  `mca15` varchar(255) COLLATE latin1_general_ci DEFAULT NULL,
  `mca16` varchar(255) COLLATE latin1_general_ci DEFAULT NULL,
  `mca17` varchar(255) COLLATE latin1_general_ci DEFAULT NULL,
  `mca18` varchar(255) COLLATE latin1_general_ci DEFAULT NULL,
  `mca19` varchar(255) COLLATE latin1_general_ci DEFAULT NULL,
  `mca20` varchar(255) COLLATE latin1_general_ci DEFAULT NULL,
  `mark` int(11) DEFAULT NULL
) ENGINE=MyISAM DEFAULT CHARSET=latin1 COLLATE=latin1_general_ci;

-- ----------------------------
-- Records of htemp_mcq_format
-- ----------------------------

-- ----------------------------
-- Table structure for htemp_mcq_ans
-- ----------------------------
DROP TABLE IF EXISTS `htemp_mcq_ans`;
CREATE TABLE `htemp_mcq_ans` (
  `course_code` varchar(255) COLLATE latin1_general_ci NOT NULL,
  `SEMESTER` varchar(255) COLLATE latin1_general_ci DEFAULT NULL,
  `exam_year` varchar(255) COLLATE latin1_general_ci NOT NULL,
  `mca1` varchar(255) COLLATE latin1_general_ci DEFAULT NULL,
  `mca2` varchar(255) COLLATE latin1_general_ci DEFAULT NULL,
  `mca3` varchar(255) COLLATE latin1_general_ci DEFAULT NULL,
  `mca4` varchar(255) COLLATE latin1_general_ci DEFAULT NULL,
  `mca5` varchar(255) COLLATE latin1_general_ci DEFAULT NULL,
  `mca6` varchar(255) COLLATE latin1_general_ci DEFAULT NULL,
  `mca7` varchar(255) COLLATE latin1_general_ci DEFAULT NULL,
  `mca8` varchar(255) COLLATE latin1_general_ci DEFAULT NULL,
  `mca9` varchar(255) COLLATE latin1_general_ci DEFAULT NULL,
  `mca10` varchar(255) COLLATE latin1_general_ci DEFAULT NULL,
  `mca11` varchar(255) COLLATE latin1_general_ci DEFAULT NULL,
  `mca12` varchar(255) COLLATE latin1_general_ci DEFAULT NULL,
  `mca13` varchar(255) COLLATE latin1_general_ci DEFAULT NULL,
  `mca14` varchar(255) COLLATE latin1_general_ci DEFAULT NULL,
  `mca15` varchar(255) COLLATE latin1_general_ci DEFAULT NULL,
  `mca16` varchar(255) COLLATE latin1_general_ci DEFAULT NULL,
  `mca17` varchar(255) COLLATE latin1_general_ci DEFAULT NULL,
  `mca18` varchar(255) COLLATE latin1_general_ci DEFAULT NULL,
  `mca19` varchar(255) COLLATE latin1_general_ci DEFAULT NULL,
  `mca20` varchar(255) COLLATE latin1_general_ci DEFAULT NULL,
  `mark` int(11) DEFAULT NULL,
  PRIMARY KEY (`course_code`,`exam_year`)
) ENGINE=MyISAM DEFAULT CHARSET=latin1 COLLATE=latin1_general_ci;

-- ----------------------------
-- Records of htemp_mcq_ans
-- ----------------------------
